#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Builds each open-source system under test in eng/open-source-suts against candidate
packages and requires every build to print what desktop .NET prints.

usage: qualify-open-source-suts.py <package directory> <version> [system ...] [--optimization PRESET]
       [--target wasm32|wasm64]

Each system is a Program.cs over stock packages from nuget.org, pinned in its
packages.txt to the versions it was tested with ("Id Version" per line, exact
versions only); packages.desktop.txt and packages.netwasm.txt, where present, add
the packages only one side takes, such as a NetWasm port of a desktop package, and
properties.netwasm.txt sets MSBuild properties of the NetWasm build ("Name=Value" per
line), such as NetWasmMissingApiAsError for a system whose libraries must reach no
member NetWasm lacks. It runs once on desktop .NET (net11.0), then as a net10.0-netwasm
program: wasm32 (a component) and wasm64 (raw Wasm), each in Debug and Release. --optimization builds every
NetWasm cell at one preset (O0, O1, O2, O3, Os or Oz) in place of each configuration's default (O0 in Debug, Oz in
Release): a compiler change can break a system only at a level its defaults never build. --target runs one
target's cells, so that two jobs can share a preset.
Every run's exit code and standard output must equal desktop's, as desktop prints it with its hardware
intrinsics or with them off. A library can take an instruction set's own paths whose output differs from
its portable one, as ImageSharp's WebP lossy encoder does on x86, and NetWasm, whose vectors are
WebAssembly's 128-bit ones, takes neither x86's nor Arm's."""

from __future__ import annotations

import argparse
import concurrent.futures
import importlib.util
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time
from typing import NamedTuple
from xml.sax.saxutils import escape as xml_escape

sys.path.insert(0, str(Path(__file__).resolve().parent))
from progress import Progress  # noqa: E402


_FAILURES_PATH = Path(__file__).with_name("build-failures.py")
_FAILURES_SPEC = importlib.util.spec_from_file_location("netwasm_build_failures", _FAILURES_PATH)
if _FAILURES_SPEC is None or _FAILURES_SPEC.loader is None:
    raise RuntimeError("cannot load the shared build failure reporting")
_FAILURES = importlib.util.module_from_spec(_FAILURES_SPEC)
_FAILURES_SPEC.loader.exec_module(_FAILURES)
build_errors = _FAILURES.build_errors
kept_log = _FAILURES.kept_log

SYSTEMS = Path(__file__).resolve().parent / "open-source-suts"
TARGETS = ("wasm32", "wasm64")
CONFIGURATIONS = ("Debug", "Release")
OPTIMIZATIONS = ("O0", "O1", "O2", "O3", "Os", "Oz")
PIN = re.compile(r"^([A-Za-z0-9_.-]+) (\d+\.\d+\.\d+(?:\.\d+)?(?:-[0-9A-Za-z.-]+)?)$")
PROPERTY = re.compile(r"^([A-Za-z_][A-Za-z0-9_-]*)=(.*)$")
TIMEOUT_SECONDS = 1200


class Run(NamedTuple):
    exit_code: int | str
    stdout: str
    log: str


def pins(text: str) -> list[tuple[str, str]]:
    """The packages.txt pins: one exact "Id Version" per line; blank lines are skipped."""
    result = []
    for line in text.splitlines():
        if not line.strip():
            continue
        match = PIN.match(line.strip())
        if match is None:
            raise ValueError(f"not an exact package pin: {line!r}")
        result.append((match[1], match[2]))
    return result


def properties(text: str) -> list[tuple[str, str]]:
    """The properties.netwasm.txt assignments: one "Name=Value" per line; blank lines are skipped."""
    result = []
    for line in text.splitlines():
        if not line.strip():
            continue
        match = PROPERTY.match(line.strip())
        if match is None:
            raise ValueError(f"not an MSBuild property assignment: {line!r}")
        result.append((match[1], match[2]))
    return result


def project(name: str, packages: list[tuple[str, str]], netwasm: bool,
            build_properties: list[tuple[str, str]] | None = None) -> str:
    """A project over the system's sources: the NetWasm SDK's net10.0-netwasm, or desktop's net11.0."""
    sdk = "NetWasm.Sdk" if netwasm else "Microsoft.NET.Sdk"
    framework = "net10.0-netwasm" if netwasm else "net11.0"
    references = "".join(f'    <PackageReference Include="{package}" Version="{version}" />\n'
                         for package, version in packages)
    assignments = "".join(f"    <{property_name}>{xml_escape(value)}</{property_name}>\n"
                          for property_name, value in build_properties or [])
    return (f'<Project Sdk="{sdk}">\n'
            "  <PropertyGroup>\n"
            "    <OutputType>Exe</OutputType>\n"
            f"    <TargetFramework>{framework}</TargetFramework>\n"
            # Neither the program's assembly nor its package identity may be one of its packages' (assembly and
            # package names ignore case, so a program named sep would be Sep's own).
            f"    <AssemblyName>OpenSourceSut.{name}</AssemblyName>\n"
            "    <Nullable>enable</Nullable>\n"
            "    <ImplicitUsings>disable</ImplicitUsings>\n"
            "    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>\n"
            "    <InvariantGlobalization>true</InvariantGlobalization>\n"
            # A system prints what desktop prints, so a library's messages are its sentences, not the resource keys
            # NetWasm's SDK answers with by default, as Blazor WebAssembly's does.
            "    <UseSystemResourceKeys>false</UseSystemResourceKeys>\n"
            # The pins are the versions tested; an advisory about one is not the program's output.
            "    <NuGetAudit>false</NuGetAudit>\n"
            + assignments
            + "  </PropertyGroup>\n"
            + (f"  <ItemGroup>\n{references}  </ItemGroup>\n" if references else "")
            + "</Project>\n")


def target_properties(target: str, optimization: str | None = None) -> list[str]:
    """wasm32 builds the default component; wasm64 has no component model, so it is raw Wasm. A preset, where
    given, replaces the configuration's default level."""
    return ([f"-p:NetWasmTarget={target}"] + (["-p:NetWasmRawWasm=true"] if target == "wasm64" else [])
            + ([f"-p:NetWasmOptimization={optimization}"] if optimization else []))


def configure(root: Path, packages: Path, version: str) -> None:
    """Points the work root at the candidate SDK and packages, and stops MSBuild's search
    for Directory.Build and Directory.Packages files there, so no enclosing repository's
    build properties or central package management reach the systems."""
    root.mkdir(parents=True, exist_ok=True)
    (root / "global.json").write_text(json.dumps(
        {"sdk": {"version": "11.0.101", "rollForward": "latestFeature"},
         "msbuild-sdks": {"NetWasm.Sdk": version}}, indent=2) + "\n")
    (root / "NuGet.Config").write_text(
        "<configuration>\n  <packageSources>\n    <clear />\n"
        f"    <add key=\"candidate\" value=\"{packages}\" />\n"
        "    <add key=\"nuget.org\" value=\"https://api.nuget.org/v3/index.json\" protocolVersion=\"3\" />\n"
        "  </packageSources>\n</configuration>\n")
    for name in ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"):
        (root / name).write_text("<Project />\n")


def system_pins(system: Path, netwasm: bool) -> list[tuple[str, str]]:
    """The shared pins, then those of the side being built."""
    side = system / ("packages.netwasm.txt" if netwasm else "packages.desktop.txt")
    return pins((system / "packages.txt").read_text()) + (pins(side.read_text()) if side.is_file() else [])


def system_properties(system: Path, netwasm: bool) -> list[tuple[str, str]]:
    """The NetWasm build's properties; the desktop build takes none."""
    path = system / "properties.netwasm.txt"
    return properties(path.read_text()) if netwasm and path.is_file() else []


def stage(system: Path, directory: Path, netwasm: bool) -> Path:
    """Copies the system's sources into a fresh project directory and writes its project."""
    shutil.rmtree(directory, ignore_errors=True)
    directory.mkdir(parents=True)
    for source in system.glob("*.cs"):
        shutil.copy2(source, directory / source.name)
    path = directory / f"{system.name}.csproj"
    path.write_text(project(system.name, system_pins(system, netwasm), netwasm, system_properties(system, netwasm)))
    return path


def run(command: list[str], cwd: Path, environment: dict[str, str]) -> Run:
    try:
        completed = subprocess.run(command, cwd=cwd, env=environment, capture_output=True, text=True,
                                   timeout=TIMEOUT_SECONDS, check=False)
        return Run(completed.returncode, completed.stdout, completed.stdout + completed.stderr)
    except subprocess.TimeoutExpired as error:
        # A timeout leaves what the process had written undecoded.
        partial = "".join(part.decode(errors="replace") if isinstance(part, bytes) else part
                          for part in (error.stdout or "", error.stderr or ""))
        return Run("timeout", "", f"timed out after {TIMEOUT_SECONDS} s\n{partial}")


def difference(expected: str, actual: str) -> str:
    """The first line where two outputs part, with its line number."""
    expected_lines, actual_lines = expected.splitlines(), actual.splitlines()
    for number, (left, right) in enumerate(zip(expected_lines, actual_lines), 1):
        if left != right:
            return f"line {number}: desktop {left!r}, NetWasm {right!r}"
    number = min(len(expected_lines), len(actual_lines)) + 1
    return f"line {number}: desktop has {len(expected_lines)} lines, NetWasm {len(actual_lines)}"



def portable(environment: dict[str, str]) -> dict[str, str]:
    """Desktop .NET's environment with hardware intrinsics off, so a library takes its portable paths."""
    return dict(environment, DOTNET_EnableHWIntrinsic="0")


def desktop(system: Path, root: Path, environment: dict[str, str]) -> list[Run] | str:
    """What desktop .NET prints with hardware intrinsics and then without, each output once, or why it could not
    be built."""
    project_path = stage(system, root / system.name / "desktop", netwasm=False)
    build = run(["dotnet", "build", str(project_path), "-c", "Release", "--disable-build-servers", "-nologo"],
                root, environment)
    if build.exit_code != 0:
        log = kept_log(project_path.parent / "build.log", build.log)
        return f"desktop build failed (whole log {log}):\n    " + build_errors(build.log)
    runs: list[Run] = []
    for variant in (environment, portable(environment)):
        executed = run(["dotnet", "run", "--project", str(project_path), "-c", "Release", "--no-build",
                        "--disable-build-servers"], root, variant)
        if all((executed.exit_code, executed.stdout) != (seen.exit_code, seen.stdout) for seen in runs):
            runs.append(executed)
    return runs


def outcome(executed: Run, expected: list[Run]) -> str | None:
    """None where a run printed what one of desktop's runs printed, or how it differs from the first."""
    if any((executed.exit_code, executed.stdout) == (reference.exit_code, reference.stdout)
           for reference in expected):
        return None
    first = expected[0]
    if executed.exit_code != first.exit_code:
        return (f"exit {executed.exit_code}, desktop {first.exit_code}; "
                f"{difference(first.stdout, executed.stdout)}\n{executed.log[-2000:]}")
    return difference(first.stdout, executed.stdout)


def qualify(system: Path, target: str, expected: list[Run], root: Path,
            environment: dict[str, str], optimization: str | None = None,
            progress: Progress | None = None) -> dict[str, str | None]:
    """Each configuration's failure for one target, or None where it printed what desktop printed."""
    project_path = stage(system, root / system.name / target, netwasm=True)
    properties = target_properties(target, optimization)
    results: dict[str, str | None] = {}
    for configuration in CONFIGURATIONS:
        cell = f"{target} {configuration}"
        started = time.monotonic()
        build = run(["dotnet", "build", str(project_path), "-c", configuration, "--disable-build-servers", "-nologo",
                     *properties], root, environment)
        if build.exit_code != 0:
            log = kept_log(project_path.parent / f"build-{configuration}.log", build.log)
            results[cell] = f"build failed (whole log {log}):\n    " + build_errors(build.log)
            if progress:
                progress.finish(f"{system.name} {cell}", time.monotonic() - started, "FAILED")
            continue
        executed = run(["dotnet", "run", "--project", str(project_path), "-c", configuration, "--no-build",
                        "--disable-build-servers", *properties], root, environment)
        failure = outcome(executed, expected)
        if failure is not None:
            failure += f"\n    whole log {kept_log(project_path.parent / f'run-{configuration}.log', executed.log)}"
        results[cell] = failure
        if progress:
            progress.finish(f"{system.name} {cell}", time.monotonic() - started, "done" if failure is None else "FAILED")
    return results


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("packages", type=Path)
    parser.add_argument("version")
    parser.add_argument("systems", nargs="*")
    parser.add_argument("--parallel", type=int, default=4)
    parser.add_argument("--work", type=Path, help="work directory (default: a new temporary directory)")
    parser.add_argument("--systems-root", type=Path, default=SYSTEMS, help="directory of systems (default: %(default)s)")
    parser.add_argument("--optimization", choices=OPTIMIZATIONS,
                        help="build every NetWasm cell at this preset (default: each configuration's own)")
    parser.add_argument("--target", choices=TARGETS, help="run only this target's cells (default: every target's)")
    arguments = parser.parse_args()
    systems_root = arguments.systems_root.resolve()
    available = sorted(path.name for path in systems_root.iterdir() if (path / "packages.txt").is_file())
    unknown = sorted(set(arguments.systems) - set(available))
    if unknown:
        raise SystemExit(f"no such system: {', '.join(unknown)} (systems: {', '.join(available)})")
    systems = [systems_root / name for name in (arguments.systems or available)]
    root = (arguments.work or Path(tempfile.mkdtemp(prefix="netwasm-open-source-suts-"))).resolve()
    configure(root, arguments.packages.resolve(), arguments.version)
    environment = dict(os.environ, NUGET_PACKAGES=str(root / ".packages"), DOTNET_CLI_TELEMETRY_OPTOUT="1")

    # Desktop runs one system at a time, restoring every pinned package, and the first NetWasm cell restores the
    # SDK's, before the parallel builds share the package folder.
    failures: dict[tuple[str, str], str | None] = {}
    expected: dict[str, list[Run]] = {}
    print(f"Desktop .NET runs {len(systems)} systems first.", flush=True)
    for system in systems:
        baseline = desktop(system, root, environment)
        if isinstance(baseline, str):
            failures[(system.name, "desktop")] = baseline
        elif silent := next((reference for reference in baseline
                             if reference.exit_code == "timeout" or not reference.stdout), None):
            log = kept_log(root / system.name / "desktop" / "run.log", silent.log)
            failures[(system.name, "desktop")] = f"desktop .NET printed nothing (exit {silent.exit_code}, " \
                                                 f"whole log {log}):\n{silent.log[-2000:]}"
        else:
            expected[system.name] = baseline
    targets = (arguments.target,) if arguments.target else TARGETS
    cells = [(system, target) for system in systems if system.name in expected for target in targets]
    if cells:
        progress = Progress(len(cells) * len(CONFIGURATIONS))
        first, *rest = cells
        failures |= {(first[0].name, cell): failure
                     for cell, failure in qualify(*first, expected[first[0].name], root, environment,
                                                  arguments.optimization, progress).items()}
        with concurrent.futures.ThreadPoolExecutor(arguments.parallel) as pool:
            futures = {(system.name, target): pool.submit(qualify, system, target, expected[system.name], root,
                                                          environment, arguments.optimization, progress)
                       for system, target in rest}
            for (name, _), future in futures.items():
                failures |= {(name, cell): failure for cell, failure in future.result().items()}
    for (name, cell), failure in sorted(failures.items()):
        print(f"{name} {cell}: {'matches desktop' if failure is None else 'FAILED: ' + failure}")
    failed = [key for key, failure in failures.items() if failure is not None]
    level = f" at {arguments.optimization}" if arguments.optimization else ""
    print(f"Open-source SUT qualification{level} {'FAIL' if failed else 'PASS'}: "
          f"{len(failures) - len(failed)} of {len(failures)} cells")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())

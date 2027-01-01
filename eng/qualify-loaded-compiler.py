#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Checks the compiler that stays loaded between the builds of `dotnet watch`, with candidate packages.

usage: qualify-loaded-compiler.py <package directory> <version> <output directory>

Every build is one that `dotnet watch` makes, with the SDK's own defaults: nothing here turns the loaded compiler on, so
packages that leave it off fail. But for the real `dotnet watch` at the end, this process stands in for the development server,
whose end the loaded compiler waits for. There a saved C# file also has to reach the page without a build, but on Windows, where
each save is one. That check runs again for net11.0-netwasm, in a project with both frameworks. A check that only one system can
make is named where it is left out. Each command's whole output is kept in the output directory."""

from __future__ import annotations

import argparse
from dataclasses import dataclass
import importlib.util
import json
import os
from pathlib import Path
import signal
import subprocess
import sys
import threading
import time
from typing import Any, Callable
import zipfile


_PROCESSES_PATH = Path(__file__).with_name("host-processes.py")
_PROCESSES_SPEC = importlib.util.spec_from_file_location("netwasm_host_processes", _PROCESSES_PATH)
if _PROCESSES_SPEC is None or _PROCESSES_SPEC.loader is None:
    raise RuntimeError("cannot load what asks the system about processes")
processes = importlib.util.module_from_spec(_PROCESSES_SPEC)
sys.modules[_PROCESSES_SPEC.name] = processes
_PROCESSES_SPEC.loader.exec_module(processes)

BUILD_SECONDS = 300
# It looks every few seconds whether to end.
ENDING_SECONDS = 30
# It waits half a minute for a development server that has ended to come back.
SERVER_GONE_SECONDS = 50
# Every five seconds it looks whether that server runs; one that it never saw gets minutes to start.
SERVER_SEEN_SECONDS = 10
# The process that makes the edits opens this small project in less, but does not say when it has. A save before that is a build.
EDITOR_OPENS_SECONDS = 20
# dotnet watch says so once it takes saves. Before that one could be lost.
WATCH_BEGINS = "Waiting for changes"
WATCH_BEGINS_SECONDS = 60
# A build that a save brings about begins within this time, also after the page has the edit.
BUILD_BEGINS_SECONDS = 10
# The output of a command that has ended is all there, unless a process it left holds it open.
OUTPUT_SECONDS = 20
RENAME_SECONDS = 10
# A request that is only passed on, or none, costs the loaded compiler less.
LEAST_WORK_SECONDS = 0.02
# How far the time of a file may lie behind the clock.
FILE_TIME_SECONDS = 0.05
GIGABYTE = 1024 ** 3
SETTINGS = ("netwasmloadedcompiler", "netwasmfastedits", "netwasmhotreload", "_netwasmmsbuildpath")
SWITCHED_OFF = "-p:NetWasmLoadedCompiler=false"
# dotnet watch is known by the path of its MSBuild.
WATCHED = "-p:_NetWasmMSBuildPath=" + os.path.join("DotnetTools", "dotnet-watch", "MSBuild.dll")
PROGRAM = """\
using System.Runtime.InteropServices.JavaScript;

public static partial class Greeter
{
    [JSExport]
    public static string Text() => "TEXT";
}
"""
# For a project with both frameworks: only the newer one compiles this, with the C# that it brings.
NEWER_PROGRAM = """\
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;

public static partial class Greeter
{
    [JSExport]
    public static string Text()
    {
#if NET11_0_OR_GREATER
        List<string> text = [with(capacity: 1), "TEXT"];
        return text[0];
#else
        return "";
#endif
    }
}
"""
NEWER_FRAMEWORK = "net11.0-netwasm"
ONE_FRAMEWORK = "<TargetFramework>net10.0-netwasm</TargetFramework>"
BOTH_FRAMEWORKS = f"<TargetFrameworks>net10.0-netwasm;{NEWER_FRAMEWORK}</TargetFrameworks>"
PROJECT = """\
<Project Sdk="NetWasm.Sdk/VERSION">
  <PropertyGroup>
    <OutputType>JsModule</OutputType>
    <NetWasmJavaScriptHosts>page;worker</NetWasmJavaScriptHosts>
    FRAMEWORKS
  </PropertyGroup>
  <ItemGroup>
    <Content Include="index.html" CopyToPublishDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
"""
# Asks what nwc asks before it starts one, in the same words.
MACHINE = """\
using System.Net.Sockets;

GC.Collect(0);
var memory = GC.GetGCMemoryInfo(GCKind.Any);
var fits = true;
var socket = Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + new string('0', 32));
try
{
    if (!OperatingSystem.IsWindows()) _ = new UnixDomainSocketEndPoint(socket);
}
catch (ArgumentOutOfRangeException)
{
    fits = false;
}

Console.WriteLine($"{memory.TotalAvailableMemoryBytes} {memory.TotalAvailableMemoryBytes - memory.MemoryLoadBytes} {fits} {Path.GetTempPath()}");
"""
PAGE = '<!doctype html>\n<html lang="en"><head><meta charset="utf-8"><title>App</title></head><body></body></html>\n'
# The entries of a package that name its version.
VERSIONED = (".nuspec", ".json", ".props", ".targets", ".mjs", ".psmdcp", ".xml")


class CheckFailed(Exception):
    """A check that did not hold."""


def require(holds: bool, what: str, details: str = "") -> None:
    if not holds:
        raise CheckFailed(f"{what}\n{details}".rstrip())
    print(f"  ok: {what}", flush=True)


def wait_until(condition: Callable[[], bool], seconds: float) -> float | None:
    """How long it took until the condition held, or None."""
    start = time.monotonic()
    while time.monotonic() - start < seconds:
        if condition():
            return time.monotonic() - start
        time.sleep(0.2)
    return None


@dataclass(frozen=True)
class LoadedCompiler:
    """A process, known by its number and its start."""

    pid: int
    started: str
    program: Path

    def processor_seconds(self) -> float | None:
        """The processor time it has used, or None once it has ended."""
        state = processes.read(self.pid)
        return state.processor_seconds if state is not None and state.started == self.started else None

    def runs(self) -> bool:
        return self.processor_seconds() is not None

    def last_seen_during(self, work: Callable[[], None]) -> float:
        """The time when it was last seen running while the work was done."""
        seen = [time.time()]
        done = threading.Event()

        def look() -> None:
            while not done.is_set():
                now = time.time()
                if not self.runs():
                    return
                seen[0] = now
                time.sleep(0.005)

        looking = threading.Thread(target=look, daemon=True)
        looking.start()
        try:
            work()
        finally:
            done.set()
            looking.join()
        return seen[0]


@dataclass(frozen=True)
class Machine:
    """What decides whether nwc starts a loaded compiler at all."""

    total: int
    free: int
    socket_fits: bool
    temporary_folder: str

    @staticmethod
    def parse(line: str) -> Machine:
        total, free, fits, folder = line.split(" ", 3)
        return Machine(int(total), int(free), fits == "True", folder)

    def describe(self) -> str:
        return f"{self.total} bytes of memory in all, {self.free} free"

    def refusal(self) -> str | None:
        """Why nwc starts none here, by the rules of its MemoryRoomChecker and PipeNameChecker."""
        if not self.socket_fits:
            return f"the path of the temporary folder is too long for a socket in it: {self.temporary_folder}"
        least_free = GIGABYTE + max(GIGABYTE, self.total // 10)
        if self.total < 7 * GIGABYTE or self.free < least_free:
            return f"too little memory: {self.describe()}; it takes {7 * GIGABYTE} in all and {least_free} free"
        return None


def running_from(folder: Path) -> dict[int, str]:
    """The processes whose command line names a program in the folder."""
    return {pid: command for pid, command in processes.command_lines().items() if str(folder).lower() in command.lower()}


def loaded_compilers(folder: Path) -> set[int]:
    return {pid for pid, command in running_from(folder).items() if " stay -nologo" in command}


class Commands:
    """Runs the .NET CLI with its own package folder, and keeps what each command says."""

    def __init__(self, output: Path, packages: Path) -> None:
        self._output = output
        self._count = 0
        self.last_output = ""
        # A setting of the machine would hide what the packages do by themselves.
        # Nor would the memory that .NET is told to use be what nwc finds.
        self._environment = {name: value for name, value in os.environ.items()
                             if name.lower() not in SETTINGS and not name.lower().startswith("dotnet_gc")}
        self._environment |= {"NUGET_PACKAGES": str(packages), "DOTNET_NOLOGO": "1", "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
                              # Those of the real dotnet watch too: they take memory that the loaded compiler needs.
                              "MSBUILDDISABLENODEREUSE": "1", "UseSharedCompilation": "false"}

    def machine(self, folder: Path) -> Machine:
        """Its last line, since the first `dotnet run` may say more."""
        folder.mkdir(exist_ok=True)
        (folder / "Machine.cs").write_text(MACHINE)
        output = self.last_output
        machine = Machine.parse(self.run(folder, "run", "Machine.cs").splitlines()[-1])
        self.last_output = output
        return machine

    def watch(self, folder: Path, *arguments: str) -> tuple[subprocess.Popen[bytes], Path]:
        """A `dotnet watch` that runs on, and the file with what it says."""
        self._count += 1
        log = self._output / f"{self._count:02}-watch.txt"
        environment = self._environment | {"DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER": "1"}
        processes.take_interrupts()
        with log.open("wb") as stream:
            return subprocess.Popen(
                ["dotnet", "watch", "--non-interactive", *arguments], cwd=folder, env=environment, stdin=subprocess.DEVNULL,
                stdout=stream, stderr=subprocess.STDOUT, **processes.OWN_GROUP), log

    def run_as_basic_user(self, folder: Path, *arguments: str) -> None:
        """Runs a command that succeeds without the administrator's rights of this process, on Windows."""
        script, log = folder / "basic-user.cmd", folder / "basic-user.txt"
        script.write_text(
            f'@set "NUGET_PACKAGES={self._environment["NUGET_PACKAGES"]}"\n@dotnet {" ".join(arguments)} > "{log}" 2>&1\n'
            "@exit %errorlevel%\n")
        code = processes.run_as_basic_user(f'cmd.exe /c "{script}"', folder, BUILD_SECONDS)
        self.last_output = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
        (self._output / "basic-user.txt").write_text(self.last_output, encoding="utf-8")
        if code != 0:
            raise CheckFailed(f"dotnet {' '.join(arguments)} without administrator rights ended with {code}")

    def describe_rights_of_basic_user(self, folder: Path, pid: int) -> str:
        """What Windows answers about a process to a user without the administrator's rights of this one."""
        script, log = folder / "rights.cmd", folder / "rights.txt"
        script.write_text(f'@"{sys.executable}" "{_PROCESSES_PATH}" {pid} > "{log}" 2>&1\n')
        code = processes.run_as_basic_user(f'cmd.exe /c "{script}"', folder, processes.COMMAND_SECONDS)
        said = log.read_text(encoding="utf-8", errors="replace").strip() if log.exists() else ""
        return said if code == 0 else f"ended with {code}: {said}"

    def run(self, folder: Path, *arguments: str) -> str:
        """The output of a command that succeeds. The output has to end with the command."""
        self._count += 1
        start = time.monotonic()
        process = subprocess.Popen(
            ["dotnet", *arguments], cwd=folder, env=self._environment, stdin=subprocess.DEVNULL,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, **processes.OWN_GROUP)
        parts: list[bytes] = []
        reader = threading.Thread(target=lambda: parts.extend(iter(lambda: process.stdout.read1(65536), b"")), daemon=True)
        reader.start()
        try:
            process.wait(BUILD_SECONDS)
        except subprocess.TimeoutExpired:
            processes.end(process)
        reader.join(OUTPUT_SECONDS)
        output_ended = not reader.is_alive()
        self.last_output = b"".join(parts).decode("utf-8", "replace")
        name = f"dotnet {' '.join(arguments)}"
        (self._output / f"{self._count:02}-{arguments[0]}.txt").write_text(f"{name}\n{self.last_output}", encoding="utf-8")
        print(f"  {name}: exit {process.poll()}, {time.monotonic() - start:.1f} s", flush=True)
        if process.poll() != 0:
            raise CheckFailed(f"{name} ended with {process.poll()} (None: not within {BUILD_SECONDS} s)")
        if not output_ended:
            raise CheckFailed(f"the output of {name} is still open {OUTPUT_SECONDS} s after its end: a process that it left holds it")
        return self.last_output


class Project:
    """A page and a worker whose text each edit changes."""

    # What the commands add for a project that leaves a choice of frameworks.
    watch_arguments: tuple[str, ...] = ()
    _frameworks = ONE_FRAMEWORK
    _program = PROGRAM
    _chosen_framework: tuple[str, ...] = ()
    # Whether a C# file can be saved without a build. On Windows each save is one.
    has_edits_without_build = not processes.WINDOWS

    def __init__(self, folder: Path, feeds: list[Path], version: str, commands: Commands) -> None:
        self.folder = folder
        self.app = folder / "App"
        self._commands = commands
        self._text = ""
        self._server = self.app / "none.server.json"
        self.app.mkdir(parents=True)
        sources = "".join(f'<add key="candidate{i}" value="{feed}" />' for i, feed in enumerate(feeds))
        (folder / "NuGet.Config").write_text(
            f"<configuration><packageSources><clear />{sources}"
            '<add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />'
            "</packageSources></configuration>\n")
        for name in ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"):
            (folder / name).write_text("<Project />\n")
        (self.app / "index.html").write_text(PAGE)
        self.use(version)

    def use(self, version: str) -> None:
        (self.app / "App.csproj").write_text(PROJECT.replace("VERSION", version).replace("FRAMEWORKS", self._frameworks))

    def serve(self) -> None:
        """Leaves the file by which a build finds its development server."""
        site = self._commands.run(
            self.app, "msbuild", "App.csproj", "-getProperty:NetWasmSiteMap", "-nodeReuse:false", WATCHED, *self._chosen_framework).split()[-1]
        self._server = Path(site + ".server.json")
        self._server.parent.mkdir(parents=True, exist_ok=True)
        self._server.write_text(json.dumps({"token": "none", "port": 1, "pid": os.getpid(), "loadPatches": False}))

    def stop_serving(self) -> None:
        """Leaves the place to a real development server."""
        self._server.unlink(missing_ok=True)

    def is_served(self) -> bool:
        """Whether a development server runs."""
        try:
            server = json.loads(self._server.read_bytes())["pid"]
        except (OSError, ValueError, KeyError):
            return False
        return processes.read(server) is not None

    def edit(self, text: str) -> None:
        self._text = text
        (self.app / "App.cs").write_text(self._program.replace("TEXT", text))

    def build(self, *properties: str) -> None:
        """A build of dotnet watch, whose module has the last edit."""
        self._dotnet("build", WATCHED, *properties)
        self._check_edit()

    def build_as_basic_user(self) -> None:
        self._commands.run_as_basic_user(self.app, *self._arguments("build", WATCHED))
        self._check_edit()

    def _check_edit(self) -> None:
        if not self.has_edit("*.wasm"):
            raise CheckFailed(f"no module of the build has the text {self._text!r}")

    def has_edit(self, modules: str) -> bool:
        """Whether a module of that name has the last edit."""
        text = self._text.encode("utf-16-le")
        try:
            return any(text in module.read_bytes() for module in (self.app / "bin").rglob(modules))
        except OSError:
            # One that is being replaced.
            return False

    def clean(self) -> None:
        self._dotnet("clean")

    def restore(self) -> None:
        self._dotnet("restore")

    def notes(self) -> list[Path]:
        return list((self.app / "obj").rglob("loaded-compiler.json"))

    def loaded(self) -> LoadedCompiler | None:
        """The loaded compiler of the project, if one runs."""
        for note in self.notes():
            try:
                process = json.loads(note.read_bytes())["Process"]
            except (OSError, ValueError):
                continue
            if (state := processes.read(process["Id"])) is not None:
                return LoadedCompiler(process["Id"], state.started, Path(process["Program"]))
        return None

    def last_build(self) -> str | None:
        """The last build after which C# files can be edited without one. There is none while a build runs."""
        return self._read_edit_note("fast-edit.json", "Identity")

    def is_editor_running(self) -> bool:
        """Whether the process that makes such edits runs."""
        process = self._read_edit_note("edit-process.json", "Id")
        return process is not None and processes.read(process) is not None

    def editor_log(self) -> str:
        """What went wrong with the edits. The user gets only a line of it."""
        return "".join(log.read_text(encoding="utf-8", errors="replace") for log in (self.app / "obj").rglob("fast-edit.log"))

    def _read_edit_note(self, name: str, value: str) -> Any:
        for note in (self.app / "obj").rglob(name):
            try:
                return json.loads(note.read_bytes())[value]
            except (OSError, ValueError, KeyError):
                continue
        return None

    def first_write_since(self, start: float) -> float | None:
        """When nwc first wrote, by the times of its modules and of the units it keeps."""
        written = [file.stat().st_mtime for root in ("obj", "bin") for file in (self.app / root).rglob("*")
                   if file.is_file() and (file.suffix == ".wasm" or "netwasm-units" in file.parts)]
        return min((moment for moment in written if moment > start), default=None)

    def _dotnet(self, verb: str, *properties: str) -> None:
        self._commands.run(self.app, *self._arguments(verb, *properties))

    @staticmethod
    def _arguments(verb: str, *properties: str) -> tuple[str, ...]:
        return verb, "App.csproj", "--disable-build-servers", "-v:minimal", *properties


class ProjectWithBothFrameworks(Project):
    """One that is built for the newer of its frameworks."""

    watch_arguments = ("--framework", NEWER_FRAMEWORK)
    _frameworks = BOTH_FRAMEWORKS
    _program = NEWER_PROGRAM
    _chosen_framework = (f"-p:TargetFramework={NEWER_FRAMEWORK}",)


class ProjectWithoutEdits(ProjectWithBothFrameworks):
    """One where dotnet watch has to see every save, as on Windows."""

    watch_arguments = (*ProjectWithBothFrameworks.watch_arguments, "--property:NetWasmFastEdits=false")
    has_edits_without_build = False


class ProjectWithoutHotReload(ProjectWithoutEdits):
    """One whose dotnet watch lists the files of both frameworks before the first build, and ends if one has no folder."""

    watch_arguments = ("--no-hot-reload", *ProjectWithoutEdits.watch_arguments)


def create_next_version(packages: Path, version: str, target: Path) -> str:
    """The same packages under another version. It is as long, so that only text entries change."""
    following = version[:-1] + ("1" if version[-1] != "1" else "2")
    target.mkdir(parents=True)
    for package in sorted(packages.glob(f"*.{version}.nupkg")):
        renamed = target / package.name.replace(version, following)
        with zipfile.ZipFile(package) as source, zipfile.ZipFile(renamed, "w", zipfile.ZIP_STORED) as copy:
            for entry in source.infolist():
                content = source.read(entry)
                if entry.filename.endswith(VERSIONED):
                    content = content.replace(version.encode(), following.encode())
                renamed_entry = zipfile.ZipInfo(entry.filename.replace(version, following))
                renamed_entry.external_attr, renamed_entry.create_system = entry.external_attr, entry.create_system
                copy.writestr(renamed_entry, content)
    return following


class Copies:
    """The copies of nwc that loaded compilers run from on Windows, a folder for each program."""

    def __init__(self, home: Path) -> None:
        self.home = home

    def folders(self) -> set[Path]:
        return set(self.home.iterdir()) if self.home.exists() else set()

    @staticmethod
    def describe_making(folder: Path, note: Path) -> str:
        """How long the copy took, by the times of the files: the folder is made first, the note is written last."""
        files = [file for file in folder.rglob("*") if file.is_file()]
        status = folder.stat()
        made = getattr(status, "st_birthtime", status.st_ctime)
        return (f"{sum(file.stat().st_size for file in files) / 1e6:.1f} MB in {len(files)} files; {note.stat().st_mtime - made:.2f} s "
                "to copy and check nwc and start it")


class Qualification:
    """The checks, in the order they need. Each leaves a loaded compiler for the next, or the project ready to start one."""

    def __init__(self, project: Project, commands: Commands, copies: Copies | None, packages: Path) -> None:
        self._project = project
        self._commands = commands
        self._copies = copies
        self._packages = packages

    def switched_off(self) -> None:
        programs = self._programs()
        running, copies = loaded_compilers(programs), self._copy_folders()
        self._project.edit("switched off")
        self._project.build(SWITCHED_OFF)
        require(not self._project.notes() and not loaded_compilers(programs) - running, "NetWasmLoadedCompiler=false leaves no process")
        require(self._copy_folders() == copies, "and no copy of nwc")

    def first_start(self) -> None:
        self._project.edit("first")
        self._project.build()
        self._running()
        print("  ok: with the default setting a compiler stays loaded after a build", flush=True)

    def copy_is_used(self) -> None:
        loaded = self._running()
        folder = loaded.program.parent
        require(folder.parent == self._copies.home, f"it runs from a copy: {loaded.program}")
        print(f"  first copy of nwc: {self._copies.describe_making(folder, self._project.notes()[0])}", flush=True)
        used = running_from(self._packages)
        require(not used, "no process runs from the package folder", "\n".join(used.values()))

    def edit_is_served(self) -> None:
        loaded = self._running()
        before = loaded.processor_seconds()
        self._project.edit("served")
        self._project.build()
        after = loaded.processor_seconds()
        require(before is not None and after is not None and self._running() == loaded, "the same process stays for the next edit")
        require(after - before > LEAST_WORK_SECONDS, f"and compiled it: {after - before:.2f} s of its processor time")

    def program_is_deleted(self) -> None:
        loaded = self._delete_program()
        self._project.edit("restored")
        self._build_after(loaded, may_stay=True)

    def program_is_replaced(self) -> None:
        """A package of the same version with another nwc, which is known by the time of its file."""
        loaded = self._delete_program()
        for program in self._packages.glob("netwasm.hosttools.*/*/tools/bin/nwc*"):
            os.utime(program)
        self._project.edit("replaced")
        self._build_after(loaded, may_stay=False)

    def _delete_program(self) -> LoadedCompiler:
        loaded = self._running()
        self._commands.run(self._project.app, "nuget", "locals", "global-packages", "--clear")
        require(not list(self._packages.glob("netwasm.*")) and loaded.runs(), "the package folder can be cleared while it runs")
        self._project.restore()
        return loaded

    def next_version(self, version: str) -> None:
        loaded = self._running()
        self._project.use(version)
        self._project.edit("next version")
        self._build_after(loaded, may_stay=False)
        if self._copies is not None:
            require(loaded.program.parent not in self._copies.folders(), "the copy of the version before is gone")

    def cleaned_project(self) -> None:
        loaded = self._running()
        self._project.clean()
        require(not loaded.runs(), "dotnet clean ends it")
        self._project.serve()
        self._project.edit("cleaned")
        self._project.build()
        require(self._running() != loaded, "the build after that starts another")

    def renamed_project(self) -> None:
        loaded = self._running()
        moved = self._project.folder.with_name(self._project.folder.name + "-renamed")
        require(wait_until(lambda: self._rename(self._project.folder, moved), RENAME_SECONDS) is not None and loaded.runs(),
                "the project can be renamed while it waits")
        try:
            took = wait_until(lambda: not loaded.runs(), ENDING_SECONDS)
        finally:
            moved.rename(self._project.folder)
        require(took is not None, "it ends once its project is gone")
        self._project.edit("renamed back")
        self._project.build()
        require(self._running() != loaded, "the build after that starts another")

    def deleted_note(self) -> None:
        loaded = self._running()
        notes = self._project.notes()
        require(len(notes) == 1, "one loaded compiler has one note")
        notes[0].unlink()
        require(wait_until(lambda: not loaded.runs(), ENDING_SECONDS) is not None, "it ends once its note is deleted")
        self._project.edit("noted")
        self._project.build()
        require(self._running() != loaded, "the build after that starts another")

    def switched_off_while_it_runs(self) -> None:
        loaded = self._running()
        others = loaded_compilers(self._programs()) - {loaded.pid}
        self._project.edit("switched off again")
        start = time.time()
        last_seen = loaded.last_seen_during(lambda: self._project.build(SWITCHED_OFF))
        self._require_gone_before_writing(loaded, last_seen, start)
        require(not self._project.notes() and not loaded_compilers(self._programs()) - others, "it leaves no note and no other process")
        self._project.edit("switched on")
        self._project.build()
        require(self._running() != loaded, "the next build with the default setting starts another")

    def basic_user(self) -> None:
        loaded = self._running()
        subprocess.run(["icacls", str(self._project.folder.parent), "/grant", "*S-1-5-32-545:(OI)(CI)F", "/T", "/Q"],
                       capture_output=True, timeout=processes.COMMAND_SECONDS, check=True)
        self._project.edit("basic user")
        # Whether the build could reach the loaded compiler, which then compiles it and stays, or was refused.
        print(f"  this user: {processes.describe_rights(loaded.pid)}", flush=True)
        print(f"  basic user: {self._commands.describe_rights_of_basic_user(self._project.folder, loaded.pid)}", flush=True)
        start, worked = time.time(), loaded.processor_seconds()
        last_seen = loaded.last_seen_during(self._project.build_as_basic_user)
        print(f"  processor time of {loaded}: {worked} s before the build, {loaded.processor_seconds()} s after it; the note names {self._project.loaded()}",
              flush=True)
        self._require_gone_before_writing(loaded, last_seen, start)

    def real_watch(self) -> None:
        """The clean ends what the checks before left, which waits for this process."""
        self._project.clean()
        self._project.stop_serving()
        self._project.edit("watched")
        watch, log = self._commands.watch(self._project.app, *self._project.watch_arguments)
        try:
            found = wait_until(lambda: self._project.is_served() or watch.poll() is not None, BUILD_SECONDS)
            require(found is not None and watch.poll() is None, "dotnet watch builds and serves the program")
            require(wait_until(lambda: WATCH_BEGINS in log.read_text(encoding="utf-8", errors="replace"), WATCH_BEGINS_SECONDS) is not None,
                    f"and says that it is {WATCH_BEGINS.lower()}")
            # A person does not save before the page is there either.
            time.sleep(SERVER_SEEN_SECONDS)
            if self._project.has_edits_without_build:
                self._save_needs_no_build()
            else:
                self._save_is_built()
            loaded = self._running()
            time.sleep(SERVER_SEEN_SECONDS)
            processes.interrupt(watch, spared=loaded.pid)
            took = wait_until(lambda: not loaded.runs(), SERVER_GONE_SECONDS)
            require(took is not None, "it ends after dotnet watch",
                    f"process {loaded.pid} still runs after {SERVER_GONE_SECONDS} s; a development server runs: {self._project.is_served()}")
            print(f"  it ended {took:.0f} s after dotnet watch was told to", flush=True)
            require(wait_until(lambda: not self._project.is_editor_running(), ENDING_SECONDS) is not None, "and so did the process of the edits")
        finally:
            processes.end(watch)
            watch.wait(ENDING_SECONDS)
            self._commands.last_output = log.read_text(encoding="utf-8", errors="replace") + self._project.editor_log()

    def real_watch_of_a_new_project(self) -> None:
        self._project.restore()
        self._project.serve()
        self.real_watch()

    def _save_is_built(self) -> None:
        self._project.edit("saved")
        require(wait_until(lambda: self._project.has_edit("*.wasm"), BUILD_SECONDS) is not None, "a save under dotnet watch is built")
        require(not self._project.is_editor_running(), "and no process makes edits without a build, which are off here")

    def _save_needs_no_build(self) -> None:
        first = self._project.last_build()
        require(first is not None, "with the default setting a build allows edits without one")
        self._project.edit("first save")
        # dotnet watch lists the C# files before the server that watches them runs, so it sees the first save as well.
        require(wait_until(lambda: self._project.last_build() not in (None, first), BUILD_SECONDS) is not None, "the first save is a build")
        require(self._project.has_edit("*.wasm"), "whose module has it")
        time.sleep(EDITOR_OPENS_SECONDS)
        require(self._project.is_editor_running(), "a process waits for the next save")
        build = self._project.last_build()
        self._project.edit("saved without a build")
        took = wait_until(lambda: self._project.has_edit("*.patch.wasm"), BUILD_SECONDS)
        require(took is not None, "the page's patch has the next save")
        time.sleep(BUILD_BEGINS_SECONDS)
        require(build is not None and self._project.last_build() == build, "and no build ran for it")
        print(f"  the patch was there after {took:.1f} s", flush=True)

    def _build_after(self, loaded: LoadedCompiler, may_stay: bool) -> None:
        """Either the loaded compiler serves the build, if the nwc of the build is the same as it, or it has to be gone
        before another process writes: two that write mix their files."""
        start, worked = time.time(), loaded.processor_seconds()
        last_seen = loaded.last_seen_during(self._project.build)
        now = self._running()
        if may_stay and now == loaded:
            work = (loaded.processor_seconds() or 0) - (worked or 0)
            require(work > LEAST_WORK_SECONDS, f"the same process compiled the next build: {work:.2f} s of its processor time")
            return
        self._require_gone_before_writing(loaded, last_seen, start)
        require(now != loaded, "and another one stays loaded")

    def _require_gone_before_writing(self, loaded: LoadedCompiler, last_seen: float, start: float) -> None:
        written = self._project.first_write_since(start)
        require(not loaded.runs() and written is not None and last_seen <= written + FILE_TIME_SECONDS,
                f"process {loaded.pid} was gone before the build's nwc wrote",
                f"runs: {loaded.runs()}, last seen at {last_seen}, first write at {written}")

    def _running(self) -> LoadedCompiler:
        loaded = self._project.loaded()
        if loaded is None:
            machine = self._commands.machine(self._project.folder / "Machine")
            raise CheckFailed("no compiler stays loaded after a build with the default setting: "
                              + (machine.refusal() or f"the packages leave it off here, or it has ended ({machine.describe()})"))
        return loaded

    def _programs(self) -> Path:
        """The folder of the programs that loaded compilers run from."""
        return self._copies.home if self._copies is not None else self._packages

    def _copy_folders(self) -> set[Path]:
        return self._copies.folders() if self._copies is not None else set()

    @staticmethod
    def _rename(source: Path, target: Path) -> bool:
        # It may be looking at the project just now.
        try:
            source.rename(target)
        except OSError:
            return False
        return True


@dataclass(frozen=True)
class Step:
    name: str
    check: Callable[[], None]
    # Why it is left out anywhere but on Windows.
    windows_only: str | None = None


def qualify(packages: Path, version: str, output: Path) -> bool:
    work = output / "work"
    work.mkdir(parents=True)
    following = create_next_version(packages, version, work / "next-version")
    commands = Commands(output, work / "packages")
    project = Project(work / "Watched", [packages, work / "next-version"], version, commands)
    newer = ProjectWithBothFrameworks(work / "WatchedNewer", [packages], version, commands)
    built = ProjectWithoutEdits(work / "WatchedBuilt", [packages], version, commands)
    restarted = ProjectWithoutHotReload(work / "WatchedRestarted", [packages], version, commands)
    copies = Copies(Path(os.environ["LOCALAPPDATA"]) / "NetWasm" / "nwc") if processes.WINDOWS else None
    checks = Qualification(project, commands, copies, work / "packages")
    steps = [
        Step("Switched off", checks.switched_off),
        Step("First start", checks.first_start),
        Step("The copy of nwc", checks.copy_is_used, "elsewhere nwc runs from its package, whose files are not locked"),
        Step("An edit", checks.edit_is_served),
        Step("The program is deleted", checks.program_is_deleted),
        Step("The program is replaced", checks.program_is_replaced),
        Step("The next version of the packages", lambda: checks.next_version(following)),
        Step("dotnet clean", checks.cleaned_project),
        Step("A renamed project", checks.renamed_project),
        Step("A deleted note", checks.deleted_note),
        Step("Switched off while it runs", checks.switched_off_while_it_runs),
        Step("A user without administrator rights", checks.basic_user, "elsewhere a user has the same rights in every process"),
        Step("A real dotnet watch", checks.real_watch),
        Step(f"A real dotnet watch for {NEWER_FRAMEWORK}", Qualification(newer, commands, copies, work / "packages").real_watch_of_a_new_project),
        Step(f"One for {NEWER_FRAMEWORK} that builds every save", Qualification(built, commands, copies, work / "packages").real_watch_of_a_new_project),
        Step("One without hot reload", Qualification(restarted, commands, copies, work / "packages").real_watch_of_a_new_project),
    ]
    left_out = [step for step in steps if step.windows_only is not None and not processes.WINDOWS]
    try:
        print(f"This machine: {commands.machine(project.folder / 'Machine').describe()}", flush=True)
        project.serve()
        for step in steps:
            if step in left_out:
                print(f"{step.name}\n  SKIPPED, only on Windows: {step.windows_only}", flush=True)
                continue
            print(step.name, flush=True)
            step.check()
    except CheckFailed as failure:
        print(f"FAILED: {failure}\n\nThe last command's whole output:\n{commands.last_output}", flush=True)
        return False
    finally:
        for loaded in (project.loaded(), newer.loaded(), built.loaded(), restarted.loaded()):
            if loaded is not None:
                os.kill(loaded.pid, signal.SIGTERM)
    print(f"{len(steps) - len(left_out)} of {len(steps)} parts passed, {len(left_out)} skipped"
          + (": " + "; ".join(step.name for step in left_out) if left_out else ""))
    return True


def main() -> int:
    # dotnet watch's own lines have pictures, which the character set of a Windows console lacks.
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("packages", type=Path)
    parser.add_argument("version")
    parser.add_argument("output", type=Path, help="a directory that does not exist yet")
    arguments = parser.parse_args()
    if not list(arguments.packages.glob(f"NetWasm.Sdk.{arguments.version}.nupkg")):
        parser.error(f"{arguments.packages} has no NetWasm.Sdk {arguments.version}")
    return 0 if qualify(arguments.packages.resolve(), arguments.version, arguments.output.resolve()) else 1


if __name__ == "__main__":
    sys.exit(main())

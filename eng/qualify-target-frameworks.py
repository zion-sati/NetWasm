#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Checks that projects can target net10.0-netwasm, net11.0-netwasm or both, with candidate packages.

usage: qualify-target-frameworks.py <package directory> <version> <output directory> --sdk <version of the .NET SDK> [--libraries]

With a .NET 10 SDK it checks what a project for net11.0-netwasm is told. With --libraries it also uses released packages: the test
framework and the libraries that are published for net10.0-netwasm. `dotnet watch` with each framework is checked by
qualify-loaded-compiler.py. Each command's whole output is kept in the output directory."""

from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from typing import Callable
import xml.etree.ElementTree as ET
import zipfile


ROOT = Path(__file__).resolve().parents[1]
FRAMEWORKS = ("net10.0-netwasm", "net11.0-netwasm")
COMMAND_SECONDS = 600
# What the .NET SDK says of a framework that is newer than itself.
NEWER_FRAMEWORK = "NETSDK1045"
# NuGet's answer to a package without a build for the project's framework.
NO_BUILD_FOR_FRAMEWORK = "NU1202"
# The version of the libraries that go with NetWasm.
RELEASED_LIBRARIES = "0.18.1"

# A package from outside, for .NET itself. Its net11.0 build has methods that .NET's runtime suspends, not a state machine in each.
ORDINARY_PROJECT = """\
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>FRAMEWORKS</TargetFrameworks>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <PropertyGroup Condition="'$(TargetFramework)' == 'net11.0'">
    <Features>$(Features);runtime-async=on</Features>
    <NoWarn>$(NoWarn);CA2252;SYSLIB5007</NoWarn>
  </PropertyGroup>
</Project>
"""
ORDINARY_CODE = """\
namespace NAMESPACE;

public static class Ordinary
{
#if NET11_0_OR_GREATER
    public static string Framework() => "net11.0";
#else
    public static string Framework() => "net10.0";
#endif

    public static async Task<int> SumAsync(int count)
    {
        var sum = 0;
        for (var i = 1; i <= count; i++)
        {
            try
            {
                await Task.Delay(1);
                sum += await OneAsync(i);
            }
            catch (InvalidOperationException error)
            {
                sum += error.Message.Length;
            }
        }

        return sum;
    }

    private static async ValueTask<int> OneAsync(int i)
    {
        await Task.Yield();
        return i == 3 ? throw new InvalidOperationException("three") : i;
    }
}
"""
STATE_MACHINE = b"SumAsync>d__"

NETWASM_PROJECT = """\
<Project Sdk="NetWasm.Sdk/VERSION">
  <PropertyGroup>
    <TargetFrameworks>net10.0-netwasm;net11.0-netwasm</TargetFrameworks>
    <ImplicitUsings>enable</ImplicitUsings>
    PROPERTIES
  </PropertyGroup>
  <ItemGroup>
    ITEMS
  </ItemGroup>
</Project>
"""
EXECUTABLE = "<OutputType>Exe</OutputType>"
LIBRARY_CODE = """\
namespace Shared;

public static class Library
{
#if NET11_0_OR_GREATER
    public static string Framework() => "net11.0-netwasm with " + BothBuilds.Ordinary.Framework();
#else
    public static string Framework() => "net10.0-netwasm with " + BothBuilds.Ordinary.Framework();
#endif
}
"""
NEW_BUILD_ONLY = """<PackageReference Include="NewBuild" Version="1.0.0" Condition="'$(TargetFramework)' == 'net11.0-netwasm'" />"""
APP_CODE = """\
#if NET11_0_OR_GREATER
List<string> parts = [with(capacity: 8), "net11.0", NewBuild.Ordinary.Framework(), $"{await NewBuild.Ordinary.SumAsync(4)}"];
#else
List<string> parts = ["net10.0"];
#endif
parts.Add(Shared.Library.Framework());
parts.Add($"{await BothBuilds.Ordinary.SumAsync(4)}");
Console.WriteLine(string.Join(", ", parts));
"""
SAYS = {
    "net10.0-netwasm": "net10.0, net10.0-netwasm with net10.0, 12",
    "net11.0-netwasm": "net11.0, net11.0, 12, net11.0-netwasm with net11.0, 12",
}
SAME_CODE = """\
var sum = 0;
foreach (var i in new[] { 1, 2, 39, -7 }.Where(i => i > 0))
{
    await Task.Yield();
    sum += i;
}

Console.WriteLine(sum);
"""
TEST_CODE = """\
using TUnit.Assertions;
using TUnit.Core;

public sealed class Tests
{
    [Test]
    public async Task UsesTheLibrary() => await Assert.That(Shared.Library.Framework()).IsNotEmpty();

#if NET11_0_OR_GREATER
    [Test]
    public async Task IsOnlyInTheNewerFramework() => await Assert.That(1).IsEqualTo(1);
#endif
}
"""
LIBRARIES = ("Hosting", "Http", "Caching.Memory", "Options.ConfigurationExtensions")
LIBRARIES_CODE = """\
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddInMemoryCollection([new("Settings:Answer", "42")]);
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("one");
builder.Services.AddOptions<Settings>().Configure<IConfiguration>((settings, configuration) =>
    settings.Answer = int.Parse(configuration["Settings:Answer"]!));
using var host = builder.Build();
var cache = host.Services.GetRequiredService<IMemoryCache>();
using var client = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient("one");
Console.WriteLine(cache.GetOrCreate("answer", _ => host.Services.GetRequiredService<IOptions<Settings>>().Value.Answer));

public sealed class Settings
{
    public int Answer { get; set; }
}
"""


class CheckFailed(Exception):
    """A check that did not hold."""


def require(holds: bool, what: str, details: str = "") -> None:
    if not holds:
        raise CheckFailed(f"{what}\n{details}".rstrip())
    print(f"  ok: {what}", flush=True)


def supports_net11(sdk: str) -> bool:
    return int(sdk.split(".")[0]) >= 11


def package_reference(name: str, version: str = "1.0.0") -> str:
    return f'<PackageReference Include="{name}" Version="{version}" />'


def last_line(output: str) -> str:
    return next((line.strip() for line in reversed(output.splitlines()) if line.strip()), "")


def passed_tests(output: str) -> list[int]:
    """How many tests passed in each run in which none failed."""
    return [int(count) for count in re.findall(r"Passed!\s+-\s+Failed:\s+0, Passed:\s+(\d+)", output)]


def netwasm_libraries(package: Path) -> set[str]:
    """The frameworks for which a package has a library."""
    with zipfile.ZipFile(package) as entries:
        return {name.split("/")[1] for name in entries.namelist() if name.startswith("lib/")}


def tested_tunit_version() -> str:
    """The released TUnit that the framework's own tests use."""
    version = ET.parse(ROOT / "tests" / "libraries" / "Directory.Build.props").getroot().findtext("PropertyGroup/NetWasmTUnitPackageVersion")
    if not version:
        raise CheckFailed("tests/libraries/Directory.Build.props sets no NetWasmTUnitPackageVersion")
    return version


class Workspace:
    """The projects, a package folder of their own, and what each command said."""

    def __init__(self, folder: Path, candidates: Path, version: str, sdk: str) -> None:
        self.folder = folder
        self.feed = folder / "feed"
        self.last_output = ""
        self._version = version
        self._count = 0
        self._environment = os.environ | {
            "NUGET_PACKAGES": str(folder / "packages"), "DOTNET_NOLOGO": "1", "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
            "DOTNET_CLI_UI_LANGUAGE": "en-US", "MSBUILDDISABLENODEREUSE": "1", "UseSharedCompilation": "false"}
        self.feed.mkdir(parents=True)
        (folder / "global.json").write_text(json.dumps({"sdk": {"version": sdk, "rollForward": "disable", "allowPrerelease": True}}))
        (folder / "NuGet.Config").write_text(
            f'<configuration><packageSources><clear /><add key="candidate" value="{candidates}" /><add key="feed" value="{self.feed}" />'
            '<add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" /></packageSources></configuration>\n')
        for name in ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"):
            (folder / name).write_text("<Project />\n")

    def add(self, name: str, project: str, code: str) -> None:
        (self.folder / name).mkdir()
        (self.folder / name / f"{name}.csproj").write_text(project)
        (self.folder / name / f"{name}.cs").write_text(code)

    def add_netwasm(self, name: str, code: str, properties: str, *items: str) -> None:
        self.add(name, NETWASM_PROJECT.replace("VERSION", self._version).replace("PROPERTIES", properties)
                 .replace("ITEMS", "\n    ".join(items)), code)

    def run(self, name: str, verb: str, *arguments: str) -> str:
        """The output of a command that succeeds."""
        code = self._start(name, verb, *arguments)
        if code != 0:
            raise CheckFailed(f"dotnet {verb} in {name} ended with {code}")
        return self.last_output

    def fail(self, name: str, verb: str, *arguments: str) -> str:
        """The output of a command that does not."""
        if self._start(name, verb, *arguments) == 0:
            raise CheckFailed(f"dotnet {verb} in {name} succeeded")
        return self.last_output

    def module(self, name: str, framework: str) -> bytes:
        return (self.folder / name / "bin" / "Release" / framework / f"{name}.wasm").read_bytes()

    def _start(self, name: str, verb: str, *arguments: str) -> int:
        self._count += 1
        command = ["dotnet", verb, *arguments]
        try:
            result = subprocess.run(command, cwd=self.folder / name, env=self._environment, stdin=subprocess.DEVNULL,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=COMMAND_SECONDS)
        except subprocess.TimeoutExpired as expired:
            self.last_output = (expired.stdout or b"").decode("utf-8", "replace")
            raise CheckFailed(f"{' '.join(command)} in {name} did not end within {COMMAND_SECONDS} s") from expired
        self.last_output = result.stdout.decode("utf-8", "replace")
        (self.folder / f"{self._count:02}-{name}-{verb}.txt").write_text(f"{' '.join(command)}\n{self.last_output}", encoding="utf-8")
        print(f"  {name}: {' '.join(command)}: exit {result.returncode}", flush=True)
        return result.returncode


class Qualification:
    def __init__(self, workspace: Workspace) -> None:
        self._workspace = workspace

    def older_sdk(self) -> None:
        self._workspace.add_netwasm("App", SAME_CODE, EXECUTABLE)
        for verb in ("restore", "build", "run"):
            framework = () if verb == "restore" else ("-f", "net11.0-netwasm")
            output = self._workspace.fail("App", verb, *framework)
            require(NEWER_FRAMEWORK in output and ".NET 11.0" in output, f"dotnet {verb} says that it takes the .NET 11 SDK", output)

    def ordinary_packages(self) -> None:
        for name, frameworks in (("BothBuilds", "net10.0;net11.0"), ("NewBuild", "net11.0")):
            self._workspace.add(name, ORDINARY_PROJECT.replace("FRAMEWORKS", frameworks), ORDINARY_CODE.replace("NAMESPACE", name))
            self._workspace.run(name, "pack", "-o", str(self._workspace.feed))
        builds = self._workspace.folder / "BothBuilds" / "bin" / "Release"
        has_state_machine = {framework: STATE_MACHINE in (builds / framework / "BothBuilds.dll").read_bytes() for framework in ("net10.0", "net11.0")}
        require(has_state_machine == {"net10.0": True, "net11.0": False}, "only the net11.0 build leaves its waiting to the runtime", str(has_state_machine))

    def library(self) -> None:
        self._workspace.add_netwasm("Shared", LIBRARY_CODE, "", package_reference("BothBuilds"))
        self._workspace.run("Shared", "pack", "-o", str(self._workspace.feed))
        built = netwasm_libraries(self._workspace.feed / "Shared.1.0.0.nupkg")
        require(built == {"net10.0-netwasm1.0", "net11.0-netwasm1.0"}, "a library's package has a build for each framework", str(built))

    def apps(self) -> None:
        self._workspace.add_netwasm("FromProject", APP_CODE, EXECUTABLE, '<ProjectReference Include="../Shared/Shared.csproj" />', NEW_BUILD_ONLY)
        self._workspace.add_netwasm("FromPackage", APP_CODE, EXECUTABLE, package_reference("Shared"), NEW_BUILD_ONLY)
        for app, configuration in (("FromProject", "Debug"), ("FromPackage", "Release")):
            for framework in FRAMEWORKS:
                said = last_line(self._workspace.run(app, "run", "-c", configuration, "-f", framework))
                require(said == SAYS[framework], f"{app} has the parts for {framework}", said)

    def publishing(self) -> None:
        for framework in FRAMEWORKS:
            target = self._workspace.folder / "published" / framework
            self._workspace.run("FromPackage", "publish", "-f", framework, "-o", str(target))
            require((target / "deployment.json").is_file() and (target / "FromPackage.wasm").is_file(), f"dotnet publish for {framework}")

    def older_framework(self) -> None:
        """No build of the package fits, and NuGet says so."""
        self._workspace.add_netwasm("TooNew", SAME_CODE, EXECUTABLE, package_reference("NewBuild"))
        output = self._workspace.fail("TooNew", "restore")
        require(any(NO_BUILD_FOR_FRAMEWORK in line and "net10.0-netwasm" in line for line in output.splitlines())
                and not any(NO_BUILD_FOR_FRAMEWORK in line and "with net11.0-netwasm" in line for line in output.splitlines()),
                "a package with only a net11.0 build is refused for net10.0-netwasm alone", output)

    def same_program(self) -> None:
        self._workspace.add_netwasm("Same", SAME_CODE, EXECUTABLE)
        self._workspace.run("Same", "build", "-c", "Release")
        older, newer = (self._workspace.module("Same", framework) for framework in FRAMEWORKS)
        require(older == newer, "the same code is the same program for both frameworks", f"{len(older)} and {len(newer)} bytes")

    def test_project(self) -> None:
        self._workspace.add_netwasm("Tests", TEST_CODE, "<IsTestProject>true</IsTestProject>",
                                    package_reference("NetWasm.TUnit", tested_tunit_version()), '<ProjectReference Include="../Shared/Shared.csproj" />')
        counts = passed_tests(self._workspace.run("Tests", "test"))
        require(sorted(counts) == [1, 2], "dotnet test runs the tests of each framework", self._workspace.last_output)

    def libraries(self) -> None:
        self._workspace.add_netwasm("Libraries", LIBRARIES_CODE, EXECUTABLE, *(
            package_reference(f"NetWasm.Microsoft.Extensions.{name}", RELEASED_LIBRARIES) for name in LIBRARIES))
        for framework in FRAMEWORKS:
            said = last_line(self._workspace.run("Libraries", "run", "-f", framework))
            require(said == "42", f"the libraries for net10.0-netwasm work with {framework}", said)


def steps_for(checks: Qualification, sdk: str, with_libraries: bool) -> list[tuple[str, Callable[[], None]]]:
    if not supports_net11(sdk):
        return [("A project for a newer framework than the SDK", checks.older_sdk)]
    steps = [
        ("Packages of .NET", checks.ordinary_packages),
        ("A library for both frameworks", checks.library),
        ("An app for both frameworks", checks.apps),
        ("Publishing it", checks.publishing),
        ("A package that is too new", checks.older_framework),
        ("The same program", checks.same_program),
    ]
    return steps + [("A test project", checks.test_project), ("Published libraries", checks.libraries)] if with_libraries else steps


def qualify(packages: Path, version: str, output: Path, sdk: str, with_libraries: bool) -> bool:
    workspace = Workspace(output, packages, version, sdk)
    steps = steps_for(Qualification(workspace), sdk, with_libraries)
    try:
        for name, check in steps:
            print(name, flush=True)
            check()
    except CheckFailed as failure:
        print(f"FAILED: {failure}\n\nThe last command's whole output:\n{workspace.last_output}", flush=True)
        return False
    print(f"{len(steps)} parts passed with the .NET SDK {sdk}")
    return True


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("packages", type=Path)
    parser.add_argument("version")
    parser.add_argument("output", type=Path, help="a directory that does not exist yet")
    parser.add_argument("--sdk", required=True, help="the .NET SDK to use")
    parser.add_argument("--libraries", action="store_true", help="also use the released test framework and libraries")
    arguments = parser.parse_args()
    if not list(arguments.packages.glob(f"NetWasm.Sdk.{arguments.version}.nupkg")):
        parser.error(f"{arguments.packages} has no NetWasm.Sdk {arguments.version}")
    return 0 if qualify(arguments.packages.resolve(), arguments.version, arguments.output.resolve(), arguments.sdk, arguments.libraries) else 1


if __name__ == "__main__":
    sys.exit(main())

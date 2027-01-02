#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Runs every test class of the compiler that stays loaded, of the copies of nwc it runs from on Windows, and of the edits that
need no build on Linux and macOS.

usage: run-loaded-compiler-tests.py [--coverage] <processes|classes> <output directory>

`processes` is the class whose tests build beside running loaded compilers, as long as all others together; `classes` is
every other one. The tests of one class run one after another in a test process, so `processes` is two halves, and where a
machine has room two test processes run at once: every test has folders and loaded compilers of its own. The classes are
those of the source folders below, or of a whole project. A class without a test that passed fails, and so does a test that
is skipped, unless it is one of those listed here that have nothing to test on this system: the tests of a running loaded
compiler skip themselves where they cannot start one. Every skipped test is named.
wasm-tools has to be on the PATH, and the .NET 10 and .NET 11 SDKs installed.

With --coverage, which changes the assemblies it measures, one test process runs at a time. Each also leaves a Coverlet report,
<output directory>/<name of its tests>/coverage.json, whose files go by
their path in the source tree, so eng/merge-coverlet-reports.py can add it to those of another system. The tests then run with
the nwc of their own framework, as the other reports' do: a branch is known by its place in the compiled code, which is another
in the nwc that ships."""

from __future__ import annotations

import argparse
import concurrent.futures
from dataclasses import dataclass
import importlib.util
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time
from types import ModuleType
import xml.etree.ElementTree as ElementTree


def _load(file: str, name: str) -> ModuleType:
    spec = importlib.util.spec_from_file_location(name, Path(__file__).with_name(file))
    if spec is None or spec.loader is None:
        raise RuntimeError(f"cannot load {file}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


processes = _load("host-processes.py", "netwasm_host_processes")
reports = _load("merge-coverlet-reports.py", "netwasm_coverlet_reports")

ROOT = Path(__file__).resolve().parents[1]
CLI_TESTS = "NetWasm.Compiler.Cli.Tests"
COMPILER_TESTS = "NetWasm.Compiler.Tests"
FAST_EDIT_TESTS = "NetWasm.FastEdits.Tests"
SHIPPED_FRAMEWORK = "net11.0"
TRX = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
# Ended by the job's limit otherwise, without a word about the test that hangs.
BUILD_MINUTES = 14
TEST_MINUTES = 20
HANGING_TEST_MINUTES = 4
NOT_FOR_WINDOWS = {
    "FileLockerTests.AFileSystemMayRoundItsTime": "a locked file cannot be opened there, not even to give it a time",
    "FileLockerTests.AFileThatCannotBeMarkedIsClosed": "its user may change the time of every file that opens",
    "FileLockerTests.NobodyElseReadsTheFile": "a file has no such mode there",
    "FileLockerTests.NotOfAFileThatIsGone": "nobody can delete a file there that is open like this",
    "FileLockerTests.WhereNothingIsLockedOnlyTheNewerOneHasIt": "files are always locked there",
    "LoadedCompilerEnderTests.ItsSocketFileIsDeleted": "a pipe is no file there",
    "LoadedCompilerProcessTests.ACopyOfARenamedProjectIsCompiledItself": "a project in use cannot be renamed there",
    "LoadedCompilerStarterTests.GivesAProcessItsInputAndLeavesIt": "needs a shell",
    "PipeNameCheckerTests.ALongFolderHasNoRoomForAPipe": "a pipe is no file there",
    "PipeNameCheckerTests.FindsTheFileOfAPipe": "a pipe is no file there",
    "RequestServerTests.ASocketFileThatIsThereIsNotReplaced": "a pipe is no file there",
    "RequestServerTests.OnlyTheUserOpensThePipe": "a pipe is no file there",
    "RunningProcessTests.AProgramThatWasDeletedKeepsItsPath": "the file of a program that runs cannot be deleted there",
    "UnusedCopyRemoverTests.ACopyThatCannotBeRemovedKeepsNoOther": "needs a folder whose files its user may not delete",
    "UnusedCopyRemoverTests.AFolderThatCannotBeReadStaysAsItIs": "needs a folder that its user may not read",
}
ONLY_FOR_WINDOWS = {
    "CheckedCopierTests.NobodyChangesACopyThatIsHeld": "only Windows refuses it to everybody",
    "ClientRightsTests.WindowsNamesAClientThatHasSaidSomething": "elsewhere the pipe decides who gets in",
    "PipeFinderTests.FindsAPipeOfWindows": "elsewhere a pipe is no file of that folder",
    "RequestServerTests.APipeThatIsOpenToEverybodyIsNotJoined": "only a pipe of Windows has an access list",
    "RunningProcessTests.OneThatTellsNeitherItsTimeNorItsProgramRuns": "elsewhere a process is not opened",
    "RunningProcessTests.OneThatWindowsRefusesToOpenRuns": "elsewhere a process is not opened",
    "RunningProcessTests.NothingOfAProcessIsInUseOnceItIsWaitedFor": "elsewhere a file in use can be deleted",
    "RunningProcessTests.WindowsRefusesNoProcessThatIsNotThere": "elsewhere a process is not opened",
    "UnusedCopyRemoverTests.ACopyThatRunsStays": "elsewhere the file of a program that runs can be deleted",
    "WindowsClosedFolderTests.AFolderThatEverybodyMayReadIsNotClosed": "only Windows has such lists",
    "WindowsClosedFolderTests.AFolderThatTakesOverTheListAboveIsNotClosed": "only Windows has such lists",
    "WindowsClosedFolderTests.ANewFolderIsForTheUserTheSystemAndAdministratorsOnly": "only Windows has such lists",
    "WindowsClosedFolderTests.ARuleThatTakesRightsAwayLeavesAFolderClosed": "only Windows has such lists",
    "WindowsClosedFolderTests.RejectsWhatIsMissing": "only Windows has such lists",
}
ONLY_FOR_LINUX = {
    "LoadedCompilerProcessTests.AnNwcThatWasStillWaitingAndTheBuildThatEndedItsLoadedCompilerCompileOneAfterTheOther": "only on Linux are a process's open files read",
    "LoadedCompilerProcessTests.AnNwcWhoseLoadedCompilerIsEndedByAnotherBuildWritesNothing": "only on Linux are a process's open files read",
    "RunningProcessTests.AnotherUsersProcessRunsWithoutItsProgram": "only on Linux is the first process known to be another user's",
    "RunningProcessTests.OneWhoseParentHasNotAskedYetHasEnded": "only on Linux is a process's state read",
}


def nothing_to_test(system: str) -> dict[str, str]:
    """The tests that may be skipped on a system, as sys.platform names it, and why."""
    if system == "win32":
        return NOT_FOR_WINDOWS | ONLY_FOR_LINUX
    return ONLY_FOR_WINDOWS if system == "linux" else ONLY_FOR_WINDOWS | ONLY_FOR_LINUX


class TestsFailed(Exception):
    """A command that failed, or results that are not what they have to be."""


@dataclass(frozen=True)
class Suite:
    """The test classes of some folders of a test project, or with `only` one of them; without folders all of the project.
    With `tests` only those methods of them, and with `without_tests` all but those."""

    project: str
    folders: tuple[str, ...] = ()
    only: str | None = None
    without: str | None = None
    tests: tuple[str, ...] = ()
    without_tests: tuple[str, ...] = ()
    # Where what it tests is switched off.
    not_on: str | None = None

    @property
    def name(self) -> str:
        return self.project + (" (first half)" if self.tests else " (second half)" if self.without_tests else "")

    def filter(self) -> str:
        if self.tests:
            return f"({self._classes_filter()})&({'|'.join(f'FullyQualifiedName~.{test}' for test in self.tests)})"
        return "&".join([f"({self._classes_filter()})", *(f"FullyQualifiedName!~.{test}" for test in self.without_tests)]) \
            if self.without_tests else self._classes_filter()

    def _classes_filter(self) -> str:
        if not self.folders:
            return f"FullyQualifiedName~{self.project}."
        names = "|".join(f"FullyQualifiedName~{self.project}.{folder}." for folder in self.folders)
        if self.only is not None:
            return f"({names})&FullyQualifiedName~.{self.only}."
        return names if self.without is None else f"({names})&FullyQualifiedName!~.{self.without}."

    def files(self, tests: Path) -> list[Path]:
        """The source files of its test classes, one for each."""
        found = []
        for folder in self.folders or ("**",):
            files = sorted((tests / self.project).glob(f"{folder}/*Tests.cs"))
            if not files:
                raise TestsFailed(f"{self.project}/{folder} has no test classes")
            found += files
        return found

    def classes(self, tests: Path) -> set[str]:
        found = {file.stem for file in self.files(tests)}
        for name in (self.only, self.without):
            if name is not None and name not in found:
                raise TestsFailed(f"{self.project} has no {name}")
        return {self.only} if self.only is not None else found - {self.without}


PROCESS_TESTS = "LoadedCompilerProcessTests"
# Half of the time of that class.
LONGEST_PROCESS_TESTS = ("WritesWhatANewNwcWrites", "AnEditIsKeptOnlyOnItsWord", "CompilesAnEditInAFolderOfItsOwn")
PARTS = {
    "processes": (
        Suite(CLI_TESTS, ("LoadedCompilers",), only=PROCESS_TESTS, tests=LONGEST_PROCESS_TESTS),
        Suite(CLI_TESTS, ("LoadedCompilers",), only=PROCESS_TESTS, without_tests=LONGEST_PROCESS_TESTS),
    ),
    "classes": (
        Suite(CLI_TESTS, ("LoadedCompilers",), without=PROCESS_TESTS),
        Suite(COMPILER_TESTS, ("LoadedCompilers", "ProgramCopies")),
        Suite(FAST_EDIT_TESTS, not_on="win32"),
    ),
}


def suites_for(part: str, system: str) -> tuple[Suite, ...]:
    return tuple(suite for suite in PARTS[part] if suite.not_on != system)


def at_once(system: str, coverage: bool) -> int:
    """How many test processes run side by side. CI's Mac has 7 GB of memory and three cores, too few for two."""
    return 1 if coverage or system == "darwin" else 2


def short_name(test: str) -> str:
    """Class and method, without the namespace and a theory's arguments."""
    return ".".join(test.split("(", 1)[0].split(".")[-2:])


def check_results(results: Path, classes: set[str], may_skip: dict[str, str]) -> str:
    """The counts and the skipped tests, when every class has a test that passed or has nothing to test here, none failed
    and only the expected ones were skipped."""
    try:
        tests = [(short_name(result.get("testName", "")), result.get("outcome"))
                 for result in ElementTree.parse(results).getroot().iter(f"{TRX}UnitTestResult")]
    except (OSError, ElementTree.ParseError) as error:
        raise TestsFailed(f"cannot read the test results: {error}") from error
    passed = [name for name, outcome in tests if outcome == "Passed"]
    skipped = {name for name, outcome in tests if outcome == "NotExecuted"}
    problems = [f"failed: {name}" for name, outcome in tests if outcome not in ("Passed", "NotExecuted")]
    problems += [f"skipped: {name}" for name in sorted(skipped - may_skip.keys())]
    ran = {name.split(".")[0] for name in [*passed, *skipped]}
    problems += [f"no test ran: {name}" for name in sorted(classes - ran)]
    if problems:
        raise TestsFailed("\n".join(problems))
    return "\n".join([
        f"{len(passed)} tests of {len(classes)} classes passed, {len(skipped)} skipped",
        *(f"  skipped: {name}: {may_skip[name]}" for name in sorted(skipped))])


class Runner:
    """Runs commands in the source tree and keeps what they say."""

    def __init__(self, output: Path) -> None:
        self._output = output
        self._told_every = 60.0

    def run(self, name: str, minutes: int, *command: str, **environment: str) -> None:
        log = self._output / f"{name}.txt"
        start = time.monotonic()
        with log.open("wb") as stream:
            process = subprocess.Popen(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                       env={**os.environ, **environment}, **processes.OWN_GROUP)
            code: int | None = None
            while code is None and time.monotonic() - start < minutes * 60:
                try:
                    code = process.wait(min(self._told_every, max(0, minutes * 60 - (time.monotonic() - start))))
                except subprocess.TimeoutExpired:
                    print(f"{name}: still running, {time.monotonic() - start:.0f} s{count_ended(log)}", flush=True)
            if code is None:
                processes.end(process)
        print(f"{name}: exit {code}, {time.monotonic() - start:.0f} s", flush=True)
        if code != 0:
            print(log.read_text(encoding="utf-8", errors="replace"), flush=True)
            raise TestsFailed(f"{name} failed" if code is not None else f"{name} did not end in {minutes} minutes")

    def build(self, name: str, project: str, *more: str) -> None:
        # CI's other test jobs build these projects with the analyzers on.
        self.run(name, BUILD_MINUTES, "dotnet", "build", project, "-c", "Release", "-nologo", "-v:minimal", "-nodeReuse:false",
                 "-p:RunAnalyzers=false", *more)

    def test(self, suite: Suite, coverage: bool) -> str:
        report = self._output / suite.name / "coverage.json"
        collected = ("/p:CollectCoverage=true", "/p:CoverletOutputFormat=json", f"/p:CoverletOutput={report.as_posix()}") if coverage else ()
        results = self._output / f"{suite.name}.trx"
        classes = suite.classes(ROOT / "tests")
        failure: TestsFailed | None = None
        try:
            # The tests start the shipped nwc, and load it too, which takes its framework.
            self.run(
                suite.name, TEST_MINUTES, "dotnet", "test", f"tests/{suite.project}", "-c", "Release", "--no-build",
                "--filter", suite.filter(), "--logger", f"trx;LogFileName={results}", "--logger", "console;verbosity=normal",
                "--blame-hang-timeout", f"{HANGING_TEST_MINUTES}m", "--blame-hang-dump-type", "none", *collected,
                # Coverlet writes the hits as the test host exits, and vstest gives it only 100 ms for that by itself.
                DOTNET_ROLL_FORWARD="LatestMajor", VSTEST_TESTHOST_SHUTDOWN_TIMEOUT="60000")
        except TestsFailed as error:
            failure = error
        if failure is not None and not results.exists():
            raise failure
        counts = check_results(results, classes, nothing_to_test(sys.platform))
        if failure is not None:
            raise failure
        if coverage:
            name_from_root(report)
        return counts


def count_ended(log: Path) -> str:
    """How many tests a log of dotnet test has seen end; nothing for the log of a build."""
    ended = re.findall(r"^  (Passed|Failed|Skipped) ", log.read_text(encoding="utf-8", errors="replace"), re.M)
    return f", {len(ended)} tests ended, {ended.count('Failed')} failed" if ended else ""


def name_from_root(report: Path) -> None:
    """Names the files of a Coverlet report by their path in the source tree, which is in another folder on every system.
    Coverlet leaves out every module whose sources it does not find, and calls that a success."""
    try:
        reports.merge_coverlet_reports([report], report, str(ROOT))
    except ValueError as error:
        raise TestsFailed(str(error)) from error
    modules = json.loads(report.read_text(encoding="utf-8"))
    if not any(name.startswith("src/") for files in modules.values() for name in files):
        raise TestsFailed(f"the coverage report {report} has no source file of this tree")


def use_shipped_nwc() -> None:
    """Puts the nwc of the framework that ships beside the tests that start it. Only that one can keep its handles to itself
    on Windows; with the other, those tests skip themselves."""
    shipped = ROOT / "src/NetWasm.Compiler.Cli/bin/Release" / SHIPPED_FRAMEWORK
    beside = [file.parent for file in (ROOT / "tests" / CLI_TESTS / "bin/Release").rglob("nwc.dll")]
    if len(beside) != 1 or not (shipped / "nwc.dll").exists():
        raise TestsFailed(f"expected one nwc beside the tests and one in {shipped}, found {beside}")
    for file in shipped.iterdir():
        if file.suffix in (".dll", ".json", ".pdb"):
            shutil.copy(file, beside[0])


def run_suites(suites: tuple[Suite, ...], output: Path, coverage: bool) -> bool:
    output.mkdir(parents=True)
    runner = Runner(output)
    try:
        for suite in suites:
            suite.classes(ROOT / "tests")
        for project in dict.fromkeys(suite.project for suite in suites):
            runner.build(f"build {project}", f"tests/{project}")
        if not coverage:
            runner.build("build nwc", "src/NetWasm.Compiler.Cli", "-f", SHIPPED_FRAMEWORK)
            use_shipped_nwc()
    except TestsFailed as failure:
        print(f"FAILED: {failure}", flush=True)
        return False
    passed = True
    with concurrent.futures.ThreadPoolExecutor(at_once(sys.platform, coverage)) as executor:
        running = [(suite, executor.submit(runner.test, suite, coverage)) for suite in suites]
        for suite, test in running:
            try:
                print(f"{suite.name}: {test.result()}", flush=True)
            except TestsFailed as failure:
                print(f"FAILED: {suite.name}\n{failure}", flush=True)
                passed = False
    return passed


def main() -> int:
    # A test's message has arrows, which the character set of a Windows console lacks.
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("part", choices=PARTS)
    parser.add_argument("output", type=Path, help="a directory that does not exist yet")
    parser.add_argument("--coverage", action="store_true", help="leave a Coverlet report of each test project too")
    arguments = parser.parse_args()
    return 0 if run_suites(suites_for(arguments.part, sys.platform), arguments.output.resolve(), arguments.coverage) else 1


if __name__ == "__main__":
    sys.exit(main())

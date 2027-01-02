#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Tests the projects that CI builds beside the compiler's own test project, two test processes at once.

usage: run-companion-tests.py <output directory> <test project>...

The tests of one class run one after another in a test process, and one class of the command line project takes as long as all
of the others need together: its six longest tests, about half of its time, get a process of their own. Every test runs once,
and a failure does not hide what the others say.
"""

from __future__ import annotations

import argparse
import concurrent.futures
from dataclasses import dataclass
import importlib.util
from pathlib import Path
import sys
import xml.etree.ElementTree as ElementTree

SPEC = importlib.util.spec_from_file_location("run_loaded_compiler_tests", Path(__file__).with_name("run-loaded-compiler-tests.py"))
loaded = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = loaded
SPEC.loader.exec_module(loaded)

AT_ONCE = 2
RESTORE_MINUTES = 10
TEST_MINUTES = 40
WANTED = "Category!=Performance"
HALF = tuple(f"FullyQualifiedName~.{loaded.PROCESS_TESTS}.{test}" for test in loaded.LONGEST_PROCESS_TESTS)


@dataclass(frozen=True)
class Tests:
    name: str
    project: str
    filter: str


def tests_of(project: str) -> list[Tests]:
    name = Path(project).stem
    if name != loaded.CLI_TESTS:
        return [Tests(name, project, WANTED)]
    return [Tests(name, project, "&".join([WANTED, *(test.replace("~", "!~") for test in HALF)])),
            Tests(f"{name} (longest)", project, f"{WANTED}&({'|'.join(HALF)})")]


def run(runner, tests: Tests, output: Path) -> str:
    results = output / f"{tests.name}.trx"
    runner.run(tests.name, TEST_MINUTES, "dotnet", "test", tests.project, "-c", "Release", "--no-build", "--no-restore",
               "--disable-build-servers", "--nologo", "--filter", tests.filter, "--logger", f"trx;LogFileName={results}",
               "--logger", "console;verbosity=normal", "--blame-hang-timeout", "20m", "--blame-hang-dump-type", "none")
    # dotnet test calls it a success when its filter finds nothing.
    try:
        outcomes = [result.get("outcome") for result in ElementTree.parse(results).getroot().iter(f"{loaded.TRX}UnitTestResult")]
    except (OSError, ElementTree.ParseError) as error:
        raise loaded.TestsFailed(f"cannot read the test results: {error}") from error
    if "Passed" not in outcomes:
        raise loaded.TestsFailed("no test ran")
    return f"{outcomes.count('Passed')} tests passed, {outcomes.count('NotExecuted')} skipped"


def test_projects(projects: list[str], output: Path) -> bool:
    output.mkdir(parents=True)
    runner = loaded.Runner(output)
    passed = True
    try:
        for project in projects:
            runner.run(f"restore {Path(project).stem}", RESTORE_MINUTES, "dotnet", "restore", project, "--disable-build-servers", "--nologo")
    except loaded.TestsFailed as failure:
        print(f"FAILED: {failure}", flush=True)
        return False
    with concurrent.futures.ThreadPoolExecutor(AT_ONCE) as executor:
        running = [(tests, executor.submit(run, runner, tests, output)) for project in projects for tests in tests_of(project)]
        for tests, result in running:
            try:
                print(f"{tests.name}: {result.result()}", flush=True)
            except loaded.TestsFailed as failure:
                print(f"FAILED: {tests.name}: {failure}", flush=True)
                passed = False
    return passed


def main() -> int:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("output", type=Path, help="a directory that does not exist yet")
    parser.add_argument("projects", nargs="+")
    arguments = parser.parse_args()
    return 0 if test_projects(arguments.projects, arguments.output.resolve()) else 1


if __name__ == "__main__":
    sys.exit(main())

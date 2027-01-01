# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import contextlib
import importlib.util
import io
import json
from pathlib import Path
import re
import sys
import tempfile
import threading
import time
import unittest
from unittest import mock


SCRIPT_PATH = Path(__file__).parents[1] / "run-loaded-compiler-tests.py"
SPEC = importlib.util.spec_from_file_location("run_loaded_compiler_tests", SCRIPT_PATH)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)

NAMESPACE = "NetWasm.Compiler.Cli.Tests.LoadedCompilers"


class ResultTests(unittest.TestCase):
    def check(self, classes: set[str], *results: tuple[str, str]) -> str:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "results.trx"
            rows = "".join(f'<UnitTestResult testName="{NAMESPACE}.{name}" outcome="{outcome}" />' for name, outcome in results)
            path.write_text(
                '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
                f"<Results>{rows}</Results></TestRun>")
            return MODULE.check_results(path, classes, {"ATests.OnlyElsewhere": "a reason"})

    def test_counts_the_tests_and_their_classes(self) -> None:
        self.assertEqual("3 tests of 2 classes passed, 0 skipped", self.check(
            {"ATests", "BTests"}, ("ATests.One", "Passed"), ("ATests.Two(name: &quot;a.b&quot;)", "Passed"), ("BTests.One", "Passed")))

    def test_no_test_at_all_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.TestsFailed, "no test ran: ATests"):
            self.check({"ATests"})

    def test_a_class_without_a_test_that_ran_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.TestsFailed, "no test ran: BTests"):
            self.check({"ATests", "BTests"}, ("ATests.One", "Passed"))

    def test_a_failed_test_fails(self) -> None:
        for outcome in ("Failed", "Aborted", "Timeout"):
            with self.subTest(outcome=outcome), self.assertRaisesRegex(MODULE.TestsFailed, "failed: ATests.Two"):
                self.check({"ATests"}, ("ATests.One", "Passed"), ("ATests.Two", outcome))

    def test_an_expected_skip_is_named_with_its_reason(self) -> None:
        self.assertEqual("0 tests of 1 classes passed, 1 skipped\n  skipped: ATests.OnlyElsewhere: a reason",
                         self.check({"ATests"}, ("ATests.OnlyElsewhere", "NotExecuted")))

    def test_any_other_skip_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.TestsFailed, "skipped: LoadedCompilerProcessTests.WritesWhatANewNwcWrites"):
            self.check({"LoadedCompilerProcessTests"}, ("LoadedCompilerProcessTests.One", "Passed"),
                       ("LoadedCompilerProcessTests.WritesWhatANewNwcWrites(platform: &quot;wasm32&quot;)", "NotExecuted"))

    def test_every_test_for_one_system_is_listed(self) -> None:
        lists = {
            "SkipUnless(OperatingSystem.IsWindows()": MODULE.ONLY_FOR_WINDOWS,
            "SkipUnless(OperatingSystem.IsLinux()": MODULE.ONLY_FOR_LINUX,
            "SkipWhen(OperatingSystem.IsWindows()": MODULE.NOT_FOR_WINDOWS,
        }
        # Each piece is one method, from its name on.
        methods = re.compile(r"^    public .*?(\w+)\(", re.MULTILINE)
        found = 0
        for suite in {suite for part in MODULE.PARTS.values() for suite in part}:
            for file in suite.files(MODULE.ROOT / "tests"):
                pieces = methods.split(file.read_text(encoding="utf-8"))[1:]
                for name, body in zip(pieces[::2], pieces[1::2]):
                    for condition, listed in lists.items():
                        if f"{condition}, " in body and not (listed is MODULE.NOT_FOR_WINDOWS and suite.not_on == "win32"):
                            found += 1
                            # A constructor skips every test of its class.
                            for test in [name] if name != file.stem else set(pieces[::2]) - {name, "Dispose"}:
                                self.assertIn(f"{file.stem}.{test}", listed)
        self.assertGreater(found, 20)

    def test_no_test_is_expected_to_be_skipped_everywhere(self) -> None:
        linux, macos, windows = (MODULE.nothing_to_test(system).keys() for system in ("linux", "darwin", "win32"))
        self.assertFalse(linux & windows)
        self.assertEqual(MODULE.ONLY_FOR_LINUX.keys(), macos & windows)
        self.assertEqual(MODULE.ONLY_FOR_LINUX.keys(), macos - linux)

    def test_missing_results_fail(self) -> None:
        with self.assertRaisesRegex(MODULE.TestsFailed, "cannot read"):
            MODULE.check_results(Path("no-such-file.trx"), {"ATests"}, {})


class RunnerTests(unittest.TestCase):
    def run_command(self, body: str, minutes: float = 1) -> tuple[str, Exception | None]:
        output = io.StringIO()
        failure = None
        with tempfile.TemporaryDirectory() as directory, contextlib.redirect_stdout(output):
            runner = MODULE.Runner(Path(directory))
            runner._told_every = 0.4
            try:
                runner.run("tests", minutes, sys.executable, "-u", "-c", "import time, sys\n" + body)
            except MODULE.TestsFailed as error:
                failure = error
        return output.getvalue(), failure

    def test_tells_how_many_tests_ended_while_they_run(self):
        output, failure = self.run_command("print('  Passed A.B [1 ms]\\n  Failed A.C [1 ms]'); time.sleep(1.5)")
        self.assertIsNone(failure)
        self.assertRegex(output, r"tests: still running, \d+ s, 2 tests ended, 1 failed\n")
        self.assertRegex(output, r"tests: exit 0, \d+ s\n$")

    def test_a_failure_shows_the_log_and_fails(self):
        output, failure = self.run_command("print('what went wrong'); sys.exit(3)")
        self.assertIn("tests failed", str(failure))
        self.assertIn("what went wrong", output)

    def test_a_command_that_does_not_end_is_ended_in_time(self):
        output, failure = self.run_command("time.sleep(60)", 0.02)
        self.assertIn("did not end in 0.02 minutes", str(failure))
        self.assertIn("tests: exit None, ", output)


class SuiteTests(unittest.TestCase):
    def test_the_classes_are_those_of_the_folders(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            folder = Path(directory) / "Some.Tests" / "Folder"
            folder.mkdir(parents=True)
            suite = MODULE.Suite("Some.Tests", ("Folder",))
            with self.assertRaisesRegex(MODULE.TestsFailed, "Some.Tests/Folder has no test classes"):
                suite.classes(Path(directory))
            (folder / "OneTests.cs").touch()
            (folder / "Helper.cs").touch()
            self.assertEqual({"OneTests"}, suite.classes(Path(directory)))

    def test_a_coverage_report_names_files_from_the_root(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            report = Path(directory) / "coverage.json"
            with self.assertRaisesRegex(MODULE.TestsFailed, "Cannot read Coverlet report"):
                MODULE.name_from_root(report)
            report.write_text(json.dumps({"nwc.dll": {str(MODULE.ROOT / "src" / "A.cs"): {}}}), encoding="utf-8")
            MODULE.name_from_root(report)
            self.assertEqual({"nwc.dll": {"src/A.cs": {}}}, json.loads(report.read_text(encoding="utf-8")))
            for empty in ({}, {"nwc.dll": {}}, {"nwc.dll": {"/elsewhere/A.cs": {}}}):
                report.write_text(json.dumps(empty), encoding="utf-8")
                with self.assertRaisesRegex(MODULE.TestsFailed, "has no source file of this tree"):
                    MODULE.name_from_root(report)

    def test_the_filter_names_every_folder(self) -> None:
        self.assertEqual("FullyQualifiedName~Some.Tests.A.|FullyQualifiedName~Some.Tests.B.",
                         MODULE.Suite("Some.Tests", ("A", "B")).filter())
        self.assertEqual("(FullyQualifiedName~Some.Tests.A.)&FullyQualifiedName~.OneTests.",
                         MODULE.Suite("Some.Tests", ("A",), only="OneTests").filter())
        self.assertEqual("(FullyQualifiedName~Some.Tests.A.)&FullyQualifiedName!~.OneTests.",
                         MODULE.Suite("Some.Tests", ("A",), without="OneTests").filter())
        self.assertEqual("FullyQualifiedName~Some.Tests.", MODULE.Suite("Some.Tests").filter())

    def test_the_halves_of_a_class_have_every_test_once(self) -> None:
        first, second = MODULE.PARTS["processes"]
        self.assertEqual(first.tests, second.without_tests)
        self.assertEqual("(FullyQualifiedName~T.)&(FullyQualifiedName~.One|FullyQualifiedName~.Two)",
                         MODULE.Suite("T", tests=("One", "Two")).filter())
        self.assertEqual("(FullyQualifiedName~T.)&FullyQualifiedName!~.One&FullyQualifiedName!~.Two",
                         MODULE.Suite("T", without_tests=("One", "Two")).filter())
        [file] = [file for file in first.files(MODULE.ROOT / "tests") if file.stem == MODULE.PROCESS_TESTS]
        methods = re.findall(r"^    public (?:async Task|void) (\w+)\(", file.read_text(encoding="utf-8"), re.MULTILINE)
        for name in first.tests:
            self.assertEqual([name], [method for method in methods if method.startswith(name)])
        self.assertGreater(len(methods), len(first.tests) + 5)

    def run_suites(self, system: str, coverage: bool, fails: str = "") -> tuple[bool, int, list[str], str]:
        lock, counts, built = threading.Lock(), {"now": 0, "most": 0}, []

        def test(_, suite, __):
            with lock:
                counts["now"] += 1
                counts["most"] = max(counts["most"], counts["now"])
            time.sleep(0.2)
            with lock:
                counts["now"] -= 1
            if suite.name == fails:
                raise MODULE.TestsFailed("one failed")
            return "passed"

        output = io.StringIO()
        with tempfile.TemporaryDirectory() as directory, contextlib.redirect_stdout(output), \
                mock.patch.object(MODULE.Runner, "test", test), mock.patch.object(MODULE, "use_shipped_nwc"), \
                mock.patch.object(MODULE.Runner, "build", lambda _, name, *__: built.append(name)), \
                mock.patch.object(MODULE.sys, "platform", system):
            passed = MODULE.run_suites(MODULE.PARTS["processes"], Path(directory) / "output", coverage)
        return passed, counts["most"], built, output.getvalue()

    def test_two_test_processes_run_at_once_where_there_is_room(self) -> None:
        for system, coverage, most in (("linux", False, 2), ("win32", False, 2), ("darwin", False, 1), ("linux", True, 1)):
            with self.subTest(system=system, coverage=coverage):
                passed, found, built, _ = self.run_suites(system, coverage)
                self.assertTrue(passed)
                self.assertEqual(most, found)
                # Both halves are of one project, which is built once.
                self.assertEqual(1, built.count(f"build {MODULE.CLI_TESTS}"))

    def test_a_half_that_fails_fails_the_part_and_the_other_still_runs(self) -> None:
        for half in MODULE.PARTS["processes"]:
            with self.subTest(half.name):
                passed, _, _, output = self.run_suites("linux", False, half.name)
                self.assertFalse(passed)
                self.assertIn(f"FAILED: {half.name}\none failed", output)
                self.assertEqual(1, output.count("half): passed"))

    def test_the_edits_are_tested_where_they_are_on(self) -> None:
        for system, tested in (("linux", True), ("darwin", True), ("win32", False)):
            with self.subTest(system):
                self.assertEqual(tested, MODULE.FAST_EDIT_TESTS in {suite.project for suite in MODULE.suites_for("classes", system)})

    def test_the_parts_have_every_class_once(self) -> None:
        tests = SCRIPT_PATH.parents[1] / "tests"
        cli = {file.stem for file in (tests / MODULE.CLI_TESTS / "LoadedCompilers").glob("*Tests.cs")}
        [alone, rest], [others, _, edits] = MODULE.PARTS["processes"], MODULE.PARTS["classes"]
        self.assertEqual({MODULE.PROCESS_TESTS}, alone.classes(tests))
        self.assertEqual({MODULE.PROCESS_TESTS}, rest.classes(tests))
        self.assertEqual(cli - {MODULE.PROCESS_TESTS}, others.classes(tests))
        self.assertTrue({"ConstructorGuardTests", "BuildStarterTests", "ProgramTests"} <= edits.classes(tests))
        with self.assertRaisesRegex(MODULE.TestsFailed, "has no RenamedTests"):
            MODULE.Suite(MODULE.CLI_TESTS, ("LoadedCompilers",), without="RenamedTests").classes(tests)


if __name__ == "__main__":
    unittest.main()

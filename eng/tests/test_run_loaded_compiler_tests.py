# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import importlib.util
from pathlib import Path
import sys
import tempfile
import unittest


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

    def test_no_test_is_expected_to_be_skipped_everywhere(self) -> None:
        linux, macos, windows = (MODULE.nothing_to_test(system).keys() for system in ("linux", "darwin", "win32"))
        self.assertFalse(linux & windows)
        self.assertEqual(MODULE.ONLY_FOR_LINUX.keys(), macos & windows)
        self.assertEqual(MODULE.ONLY_FOR_LINUX.keys(), macos - linux)

    def test_missing_results_fail(self) -> None:
        with self.assertRaisesRegex(MODULE.TestsFailed, "cannot read"):
            MODULE.check_results(Path("no-such-file.trx"), {"ATests"}, {})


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

    def test_the_filter_names_every_folder(self) -> None:
        self.assertEqual("FullyQualifiedName~Some.Tests.A.|FullyQualifiedName~Some.Tests.B.",
                         MODULE.Suite("Some.Tests", ("A", "B")).filter())
        self.assertEqual("(FullyQualifiedName~Some.Tests.A.)&FullyQualifiedName~.OneTests.",
                         MODULE.Suite("Some.Tests", ("A",), only="OneTests").filter())
        self.assertEqual("(FullyQualifiedName~Some.Tests.A.)&FullyQualifiedName!~.OneTests.",
                         MODULE.Suite("Some.Tests", ("A",), without="OneTests").filter())

    def test_the_parts_have_every_class_once(self) -> None:
        tests = SCRIPT_PATH.parents[1] / "tests"
        cli = {file.stem for file in (tests / MODULE.CLI_TESTS / "LoadedCompilers").glob("*Tests.cs")}
        [alone], [others, _] = MODULE.PARTS["processes"], MODULE.PARTS["classes"]
        self.assertEqual({MODULE.PROCESS_TESTS}, alone.classes(tests))
        self.assertEqual(cli - {MODULE.PROCESS_TESTS}, others.classes(tests))
        with self.assertRaisesRegex(MODULE.TestsFailed, "has no RenamedTests"):
            MODULE.Suite(MODULE.CLI_TESTS, ("LoadedCompilers",), without="RenamedTests").classes(tests)


if __name__ == "__main__":
    unittest.main()

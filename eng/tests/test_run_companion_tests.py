# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import contextlib
import importlib.util
import io
from pathlib import Path
import sys
import tempfile
import threading
import time
import unittest
from unittest import mock


SPEC = importlib.util.spec_from_file_location("run_companion_tests", Path(__file__).resolve().parents[1] / "run-companion-tests.py")
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)
CLI = "tests/NetWasm.Compiler.Cli.Tests/NetWasm.Compiler.Cli.Tests.csproj"
OTHER = "tests/Other.Tests/Other.Tests.csproj"


class RunCompanionTestsTests(unittest.TestCase):
    def run_projects(self, fails="", finds_nothing=""):
        lock, now, most, ran = threading.Lock(), [0], [0], []

        def run(_, name, minutes, *command):
            ran.append((name, command))
            if command[1] == "restore":
                return
            with lock:
                now[0] += 1
                most[0] = max(most[0], now[0])
            time.sleep(0.2)
            with lock:
                now[0] -= 1
            results = Path(next(part for part in command if part.startswith("trx;")).split("=", 1)[1])
            row = "" if name == finds_nothing else '<UnitTestResult testName="A.B" outcome="Passed" />'
            results.write_text(f'<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>{row}</Results></TestRun>')
            if name == fails:
                raise MODULE.loaded.TestsFailed("one failed")

        output = io.StringIO()
        with tempfile.TemporaryDirectory() as directory, mock.patch.object(MODULE.loaded.Runner, "run", run), \
                contextlib.redirect_stdout(output):
            passed = MODULE.test_projects([CLI, OTHER], Path(directory) / "output")
        return passed, most[0], ran, output.getvalue()

    def test_restores_one_after_another_and_then_tests_two_at_once(self):
        passed, most, ran, output = self.run_projects()
        self.assertTrue(passed)
        self.assertEqual(2, most)
        self.assertEqual(["restore", "restore", "test", "test", "test"], [command[1] for _, command in ran])
        self.assertEqual(3, output.count("1 tests passed"))

    def test_a_failure_does_not_hide_the_others(self):
        for name in ("NetWasm.Compiler.Cli.Tests", "NetWasm.Compiler.Cli.Tests (longest)", "Other.Tests"):
            with self.subTest(name):
                passed, _, ran, output = self.run_projects(fails=name)
                self.assertFalse(passed)
                self.assertIn(f"FAILED: {name}: one failed", output)
                self.assertEqual((5, 2), (len(ran), output.count("1 tests passed")))

    def test_a_filter_that_finds_nothing_fails(self):
        passed, _, _, output = self.run_projects(finds_nothing="Other.Tests")
        self.assertFalse(passed)
        self.assertIn("FAILED: Other.Tests: no test ran", output)

    def test_what_one_half_runs_the_other_leaves_out(self):
        rest, longest = MODULE.tests_of(CLI)
        names = MODULE.loaded.LONGEST_PROCESS_TESTS
        self.assertEqual("Category!=Performance&(" + "|".join(f"FullyQualifiedName~.LoadedCompilerProcessTests.{name}" for name in names) + ")",
                         longest.filter)
        self.assertEqual("&".join(["Category!=Performance", *(f"FullyQualifiedName!~.LoadedCompilerProcessTests.{name}" for name in names)]),
                         rest.filter)
        [other] = MODULE.tests_of(OTHER)
        self.assertEqual("Category!=Performance", other.filter)


if __name__ == "__main__":
    unittest.main()

# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


SCRIPT = Path(__file__).resolve().parents[1] / "run-tests-with-progress.py"
SPEC = importlib.util.spec_from_file_location("run_tests_with_progress", SCRIPT)
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)
FAKE = """
import sys, time
lines, code = sys.argv[1], int(sys.argv[2])
for line in lines.split("|"):
    if line == "wait": time.sleep(0.7)
    else: print(line, flush=True)
print("given " + " ".join(sys.argv[3:]), file=sys.stderr, flush=True)
sys.exit(code)
"""


class RunTestsWithProgressTests(unittest.TestCase):
    def run_script(self, lines: str, code: int = 0, *options: str):
        return subprocess.run([sys.executable, str(SCRIPT), *options, "--", sys.executable, "-c", FAKE, lines, str(code), "-c", "Release"],
                              capture_output=True, text=True, encoding="utf-8", check=False, timeout=30)

    def test_counts_passed_tests_and_passes_everything_else_on(self):
        failure = "  Failed A.B(text: \"[1 ms] x\") [3 ms]|  Error Message:|   Assert.Equal() Failure"
        result = self.run_script(f"Starting|  Passed A.A [< 1 ms]|  Passed A.C(x: 1) [1 m 2 s]|{failure}|  Skipped A.D [1 ms]|Failed!  - Failed: 1", 1)
        self.assertEqual(1, result.returncode)
        lines = result.stdout.splitlines()
        for line in ["Starting", *failure.split("|"), "  Skipped A.D [1 ms]", "Failed!  - Failed: 1",
                     "given -c Release --logger console;verbosity=normal"]:
            self.assertIn(line, lines)
        self.assertNotIn("Passed", result.stdout)
        self.assertRegex(lines[-1], r"^Tests: 4 ended, 1 failed, 0m\d\ds so far$")

    def test_keeps_what_only_looks_like_a_passed_test(self):
        for line in ("  Passed the point of no return", "Passed!  - Failed:     0, Passed:  3, Total: 3 [1 s]", "    Passed A.B [1 ms]"):
            with self.subTest(line):
                self.assertIn(line, self.run_script(line).stdout)

    def test_tells_the_count_while_the_tests_run(self):
        result = self.run_script("  Passed A.A [1 ms]|wait|  Passed A.B [1 ms]", 0, "--seconds", "0.3")
        self.assertIn("Tests: 1 ended, 0 failed", result.stdout)
        self.assertIn("Tests: 2 ended, 0 failed", result.stdout.splitlines()[-1])

    def test_keeps_the_exit_code(self):
        for code in (0, 1, 134):
            self.assertEqual(code % 256, self.run_script("x", code).returncode)

    def test_knows_the_total_from_the_plan(self):
        with tempfile.TemporaryDirectory() as directory:
            listing, plan = Path(directory) / "tests.list", Path(directory) / "plan.json"
            listing.write_text("The following Tests are available:\n    N.A.One\n    N.A.Two(x: 1)\n    N.A.Two(x: 2)\n    N.B.Three(x: 1)\n"
                               "    N.B.Three(x: 2)\n", encoding="utf-8")
            plan.write_text(json.dumps({"items": [{"method": "N.A.One", "displayName": None}, {"method": "N.A.Two", "displayName": None},
                                                  {"method": "N.B.Three", "displayName": "N.B.Three(x: 2)"}]}), encoding="utf-8")
            self.assertEqual(4, MODULE.count_planned(listing, plan))
            options = ("--listing", str(listing), "--plan", str(plan))
            self.assertIn("Tests: 1 of about 4 (25%) ended", self.run_script("  Passed N.A.One [1 ms]", 0, *options).stdout)
            plan.write_text("{}", encoding="utf-8")
            result = self.run_script("  Passed N.A.One [1 ms]", 0, *options)
            self.assertEqual(0, result.returncode)
            self.assertIn("The number of tests is not known", result.stdout)


if __name__ == "__main__":
    unittest.main()

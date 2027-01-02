# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import contextlib
import io
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "eng"))
import progress  # noqa: E402


class ProgressScriptTests(unittest.TestCase):
    def run_script(self, body: str, seconds: str = "60", summary: bool = True):
        with tempfile.TemporaryDirectory() as directory:
            table = Path(directory) / "summary.md"
            environment = {**os.environ, "NETWASM_PROGRESS_SECONDS": seconds}
            environment.pop("GITHUB_STEP_SUMMARY", None)
            if summary:
                environment["GITHUB_STEP_SUMMARY"] = table.as_posix()
            result = subprocess.run(
                [shutil.which("bash"), "-e", "-o", "pipefail", "-u", "-c", f"source eng/progress.sh\n{body}"],
                cwd=ROOT, env=environment, capture_output=True, text=True, check=False, timeout=30)
            return result, table.read_text(encoding="utf-8") if table.exists() else None

    def test_numbers_the_parts_and_leaves_a_table(self):
        result, table = self.run_script('progress_start "Build" 2; progress "Restore"; echo work; progress "Compile"')
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(
            ["[1/2] Restore (N so far)", "work", "[1/2] Restore: done after N", "[2/2] Compile (N so far)",
             "[2/2] Compile: done after N"], re.sub(r"\d+m\d\ds", "N", result.stdout).splitlines())
        self.assertEqual(
            "### Build\n\n| Part | Time | Result |\n|---|---:|---|\n| Restore | N | done |\n| Compile | N | done |\n",
            re.sub(r"\d+m\d\ds", "N", table))

    def test_only_the_script_itself_ends_a_part(self):
        # A ticker stopped at its start runs the script's trap, as this process of the script does.
        result, table = self.run_script('progress_start "Build" 1; progress "Restore"; (progress_end 7); echo work')
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["[1/1] Restore (N so far)", "work", "[1/1] Restore: done after N"],
                         re.sub(r"\d+m\d\ds", "N", result.stdout).splitlines())
        self.assertEqual(1, table.count("Restore"))

    def test_a_failure_names_its_part_and_keeps_its_exit_code(self):
        result, table = self.run_script('progress_start "Build" 2; progress "Restore"; (exit 7); progress "Compile"')
        self.assertEqual(7, result.returncode)
        self.assertIn("[1/2] Restore: FAILED after", result.stdout)
        self.assertNotIn("Compile", result.stdout)
        self.assertRegex(table, r"\| Restore \| \S+ \| FAILED \|\n$")

    def test_says_that_a_long_part_still_runs(self):
        result, _ = self.run_script('progress_start "Build" 1; progress "Compile"; sleep 2.6', seconds="1")
        self.assertIn("[1/1] Compile: still running, 0m01s", result.stdout)

    def test_holds_no_output_open_after_the_script(self):
        started = time.monotonic()
        result, _ = self.run_script('progress_start "Build" 1; progress "Compile"')
        self.assertEqual(0, result.returncode)
        self.assertLess(time.monotonic() - started, 20)

    def test_leaves_the_trap_and_the_jobs_of_its_script_alone(self):
        result, _ = self.run_script(
            "trap 'progress_end \"$?\"; echo cleaned' EXIT; progress_start \"Build\" 1; progress \"Compile\"; "
            'echo "jobs: $(jobs -pr | wc -l | tr -d " ")"; wait; exit 3')
        self.assertEqual(3, result.returncode)
        self.assertIn("jobs: 0", result.stdout)
        self.assertRegex(result.stdout, r"FAILED after \d+m\d\ds\ncleaned\n$")

    def test_works_where_there_is_no_summary(self):
        result, table = self.run_script('progress_start "Build" 1; progress "Compile"', summary=False)
        self.assertEqual((0, None), (result.returncode, table))

    def test_a_summary_that_cannot_be_written_fails_nothing(self):
        result, _ = self.run_script('GITHUB_STEP_SUMMARY=/no/such/folder/x; progress_start "Build" 1; progress "Compile"')
        self.assertEqual(0, result.returncode, result.stderr)


class ProgressTests(unittest.TestCase):
    def test_counts_what_ended(self):
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            told = progress.Progress(2)
            told.finish("one", 61)
            told.finish("two", 5.9, "FAILED")
        self.assertRegex(output.getvalue(), r"^\[1/2\] one: done after 1m01s \(\S+ so far\)\n"
                                            r"\[2/2\] two: FAILED after 0m05s \(\S+ so far\)\n$")


class WorkflowTests(unittest.TestCase):
    def test_each_script_announces_as_many_parts_as_it_has(self):
        ci = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
        step = ci[ci.index("- name: Build and test remaining projects"):ci.index("  compiler:\n    name: Test / compiler")]
        remaining, runtime_pack = map(int, re.search(r"== 'remaining' && (\d+) \|\| (\d+)", step).groups())
        lane = step[step.index("== runtime-pack ]]; then"):step.rindex("          else\n")]
        only_remaining = re.findall(r"== remaining \]\]; then\n(.*?)\n          fi", step, re.S)
        parts = step.count(' progress "')
        in_lane = lane.count(' progress "')
        self.assertEqual(remaining, parts - in_lane)
        after = step[step.rindex("          else\n"):].count(' progress "')
        self.assertEqual(runtime_pack, parts - after - sum(body.count(' progress "') for body in only_remaining))

        compiler = (ROOT / ".github/workflows/compiler-tests.yml").read_text(encoding="utf-8")
        build = compiler[:compiler.index("  companions:\n    name:")]
        fixed = int(re.search(r'"\$\(\( (\d+) \+ \$\{#companions', build).group(1))
        self.assertEqual(fixed + 1, build.count(' progress "'))  # One stands in the loop over the companions.

        packages = (ROOT / "eng/build-packages.sh").read_text(encoding="utf-8")
        self.assertEqual(int(re.search(r'progress_start "[^"]+" (\d+)', packages).group(1)),
                         len(re.findall(r'^progress "', packages, re.M)))

    def test_every_workflow_of_ci_shows_python_output_at_once(self):
        for name in ("ci.yml", "compiler-tests.yml"):
            self.assertIn("\n  PYTHONUNBUFFERED: 1\n", (ROOT / ".github/workflows" / name).read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()

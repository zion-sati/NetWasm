# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


SCRIPT = Path(__file__).resolve().parents[1] / "side-by-side.sh"
# Each command notes its start and end, so the notes tell how many ran at once.
NOTED = """
set -euo pipefail
source "$1"
noted() { echo "+ $1" >> "$NOTES"; sleep "$2"; echo "- $1" >> "$NOTES"; return "$3"; }
"""


class SideBySideTests(unittest.TestCase):
    def run_script(self, body: str) -> tuple[subprocess.CompletedProcess[str], list[str]]:
        with tempfile.TemporaryDirectory() as directory:
            notes = Path(directory) / "notes.txt"
            notes.touch()
            result = subprocess.run(
                [shutil.which("bash"), "-c", NOTED + body, "bash", SCRIPT.as_posix()],
                capture_output=True, text=True, check=False, timeout=60,
                env={**os.environ, "NOTES": notes.as_posix()})
            return result, notes.read_text(encoding="utf-8").splitlines()

    @staticmethod
    def most_at_once(notes: list[str]) -> int:
        running = most = 0
        for note in notes:
            running += 1 if note.startswith("+") else -1
            most = max(most, running)
        return most

    def test_runs_one_at_a_time_in_order_by_default(self):
        result, notes = self.run_script("for i in 1 2 3; do start_side_by_side noted $i 0.1 0; done; finish_side_by_side")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["+ 1", "- 1", "+ 2", "- 2", "+ 3", "- 3"], notes)

    def test_runs_up_to_its_limit_at_once_and_never_more(self):
        result, notes = self.run_script(
            "side_by_side_limit=3; for i in 1 2 3 4 5 6 7; do start_side_by_side noted $i 0.5 0; done; finish_side_by_side")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(14, len(notes))
        self.assertEqual(3, self.most_at_once(notes))

    def test_a_long_command_does_not_hold_back_the_others(self):
        result, notes = self.run_script("""
            side_by_side_limit=2
            start_side_by_side noted long 2 0
            for i in 1 2 3; do start_side_by_side noted $i 0.1 0; done
            finish_side_by_side""")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("- long", notes[-1])

    def test_waits_for_all_and_gives_the_first_failure(self):
        result, notes = self.run_script("""
            side_by_side_limit=4
            start_side_by_side noted 1 0.3 0; start_side_by_side noted 2 0.2 7
            start_side_by_side noted 3 0.1 9; start_side_by_side noted 4 0.4 0
            status=0; finish_side_by_side || status=$?; echo "$status" """)
        self.assertEqual("7", result.stdout.strip(), result.stderr)
        self.assertEqual(8, len(notes))

    def test_a_failure_ends_a_script_that_stops_at_errors(self):
        result, _ = self.run_script("start_side_by_side noted 1 0 5; finish_side_by_side; echo reached")
        self.assertEqual(5, result.returncode)
        self.assertNotIn("reached", result.stdout)

    def test_a_function_stops_at_its_own_first_error(self):
        result, _ = self.run_script("broken() { false; echo reached; }; start_side_by_side broken; finish_side_by_side")
        self.assertEqual(1, result.returncode)
        self.assertNotIn("reached", result.stdout)

    def test_forgets_what_it_has_waited_for(self):
        result, _ = self.run_script("""
            finish_side_by_side
            start_side_by_side noted 1 0 3; finish_side_by_side || true
            start_side_by_side noted 2 0 0; finish_side_by_side""")
        self.assertEqual(0, result.returncode, result.stderr)

    def test_a_command_does_not_read_the_list_it_was_started_from(self):
        result, _ = self.run_script("""
            seen=0
            while read -r line; do seen=$((seen + 1)); start_side_by_side cat; done <<< $'a\\nb\\nc'
            finish_side_by_side; echo "$seen" """)
        self.assertEqual("3", result.stdout.strip(), result.stderr)


if __name__ == "__main__":
    unittest.main()

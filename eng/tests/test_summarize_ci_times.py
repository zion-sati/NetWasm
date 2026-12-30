# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
from pathlib import Path
import unittest


SPEC = importlib.util.spec_from_file_location("summarize_ci_times", Path(__file__).resolve().parents[1] / "summarize-ci-times.py")
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)


def job(name, start, end, conclusion="success", steps=()):
    return {"name": name, "started_at": start and f"2026-01-01T10:{start}Z", "completed_at": end and f"2026-01-01T10:{end}Z",
            "conclusion": conclusion,
            "steps": [{"name": step, "started_at": f"2026-01-01T10:{a}Z", "completed_at": f"2026-01-01T10:{b}Z"} for step, a, b in steps]}


class SummarizeCiTimesTests(unittest.TestCase):
    def test_lists_the_jobs_of_every_page_with_the_longest_first(self):
        text = MODULE.summarize([
            {"jobs": [job("a | b", "00:00", "02:30", steps=[("Set up", "00:00", "00:10"), ("Build", "00:10", "02:30")]),
                      job("left out", "00:00", "00:00", "skipped")]},
            {"jobs": [job("slow", "01:00", "11:00", "failure"), job("this one", "11:00", None, None), job("waits", None, None, None)]}])
        self.assertIn("2 jobs took 11m00s from the first start to the last end, and 12m30s of machine time together.", text)
        self.assertEqual(["| slow | 1m00s | 10m00s |  | failure |", "| a \\| b | 0m00s | 2m30s | Build (2m20s) | success |"],
                         text.splitlines()[6:])

    def test_says_so_when_nothing_has_ended(self):
        self.assertEqual("No job has ended yet.\n", MODULE.summarize([{"jobs": []}]))


if __name__ == "__main__":
    unittest.main()

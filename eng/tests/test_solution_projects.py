# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import re
import subprocess
import unittest
from pathlib import Path


REPOSITORY_ROOT = Path(__file__).parents[2]
SOLUTIONS = (
    REPOSITORY_ROOT / "NetWasm.slnx",
    REPOSITORY_ROOT / "scripts/oss-export/templates/netwasm/NetWasm.slnx",
)


def listed(solution: Path) -> set[str]:
    return set(re.findall(r'<Project Path="([^"]+)"', solution.read_text(encoding="utf-8")))


def libraries() -> list[str]:
    tracked = subprocess.run(["git", "-C", str(REPOSITORY_ROOT), "ls-files", "src/libraries/*/*.csproj"],
                             capture_output=True, text=True, check=True).stdout.split()
    return sorted(tracked)


class SolutionProjectsTests(unittest.TestCase):
    # The package build compiles the solution in Release and NetWasm.App.Runtime collects each library's Release
    # assembly: a library the solution leaves out builds only through project references, in their configuration.
    def test_every_library_is_in_each_solution(self) -> None:
        projects = libraries()
        self.assertTrue(projects)
        for solution in (path for path in SOLUTIONS if path.exists()):
            with self.subTest(solution=solution.relative_to(REPOSITORY_ROOT).as_posix()):
                self.assertEqual([], [project for project in projects if project not in listed(solution)])


if __name__ == "__main__":
    unittest.main()

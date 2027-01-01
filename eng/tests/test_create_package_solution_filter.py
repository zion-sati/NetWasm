# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "eng" / "create-package-solution-filter.py"


class PackageSolutionFilterTests(unittest.TestCase):
    def run_script(self, solution: Path, output: Path) -> subprocess.CompletedProcess[str]:
        return subprocess.run([sys.executable, str(SCRIPT), str(solution), str(output)],
                              capture_output=True, text=True, check=False)

    def filtered(self) -> list[str]:
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "packages.slnf"
            result = self.run_script(ROOT / "NetWasm.slnx", output)
            self.assertEqual(0, result.returncode, result.stderr)
            solution = json.loads(output.read_text(encoding="utf-8"))["solution"]
            self.assertEqual((ROOT / "NetWasm.slnx").resolve(), Path(solution["path"]))
            return solution["projects"]

    def test_leaves_out_the_test_projects_only(self):
        listed = re.findall(r'<Project Path="([^"]+)"', (ROOT / "NetWasm.slnx").read_text(encoding="utf-8"))
        self.assertEqual([path for path in listed if not path.startswith("tests/")], self.filtered())

    def packed(self) -> list[str]:
        script = (ROOT / "eng" / "build-packages.sh").read_text(encoding="utf-8")
        packed = re.search(r"^projects=\(\n(.*?)^\)", script, re.S | re.M)
        self.assertIsNotNone(packed)
        return packed.group(1).split()

    def test_holds_every_project_the_package_build_packs(self):
        self.assertEqual([], sorted(set(self.packed()) - set(self.filtered())))

    def test_no_packaged_project_refers_to_a_test_project(self):
        for project in self.packed():
            with self.subTest(project=project):
                references = re.findall(r'<ProjectReference Include="([^"]+)"',
                                        (ROOT / project).read_text(encoding="utf-8-sig"))
                self.assertEqual([], [path for path in references if "tests" in re.split(r"[/\\\\]", path)])

    def test_refuses_a_solution_of_test_projects_only(self):
        with tempfile.TemporaryDirectory() as directory:
            solution = Path(directory) / "Only.slnx"
            solution.write_text('<Solution><Project Path="tests/A/A.csproj" /></Solution>', encoding="utf-8")
            result = self.run_script(solution, Path(directory) / "out.slnf")
            self.assertNotEqual(0, result.returncode)
            self.assertIn("names no project outside tests/", result.stderr)


if __name__ == "__main__":
    unittest.main()

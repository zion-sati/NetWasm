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
SCRIPT = ROOT / "eng" / "create-solution-filter.py"
SOLUTION = ROOT / "NetWasm.slnx"
COMPILER_TESTS = "tests/NetWasm.Compiler.Tests/NetWasm.Compiler.Tests.csproj"
RUNTIME_PACK_TESTS = "tests/NetWasm.Runtime.Pack.Tests/NetWasm.Runtime.Pack.Tests.csproj"
PROJECT = r"tests/[\w./]+\.csproj"


def run_script(solution: Path, output: Path, *without: str) -> subprocess.CompletedProcess[str]:
    return subprocess.run([sys.executable, str(SCRIPT), str(solution), str(output), "--without", *without],
                          capture_output=True, text=True, check=False)


class SolutionFilterTests(unittest.TestCase):
    def test_leaves_out_what_it_is_told_to_and_nothing_else(self):
        listed = re.findall(r'<Project Path="([^"]+)"', SOLUTION.read_text(encoding="utf-8"))
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "some.slnf"
            result = run_script(SOLUTION, output, COMPILER_TESTS)
            self.assertEqual(0, result.returncode, result.stderr)
            solution = json.loads(output.read_text(encoding="utf-8"))["solution"]
        self.assertEqual(SOLUTION, Path(solution["path"]))
        self.assertIn(COMPILER_TESTS, listed)
        self.assertEqual([path for path in listed if path != COMPILER_TESTS], solution["projects"])

    def test_refuses_a_project_the_solution_does_not_name(self):
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "some.slnf"
            result = run_script(SOLUTION, output, COMPILER_TESTS, "tests/Renamed/Renamed.csproj")
            self.assertNotEqual(0, result.returncode)
            self.assertIn("does not name tests/Renamed/Renamed.csproj", result.stderr)
            self.assertFalse(output.exists())

    def test_refuses_to_leave_out_every_project(self):
        with tempfile.TemporaryDirectory() as directory:
            solution = Path(directory) / "Only.slnx"
            solution.write_text('<Solution><Project Path="tests/A/A.csproj" /></Solution>', encoding="utf-8")
            result = run_script(solution, Path(directory) / "some.slnf", "tests/A/A.csproj")
            self.assertNotEqual(0, result.returncode)
            self.assertIn("names no other project", result.stderr)


class WorkflowTests(unittest.TestCase):
    """A project the remaining projects' job leaves out has to be tested by another job, or CI tests it nowhere."""

    def setUp(self) -> None:
        self.ci = (ROOT / ".github" / "workflows" / "ci.yml").read_text(encoding="utf-8")

    def test_another_job_tests_every_project_that_is_left_out(self):
        left_out = re.search(r"create-solution-filter\.py .*?--without((?:\s+\\\n\s+tests/\S+)+)", self.ci)
        companions = re.search(rf"^      companions: >-\n((?:        {PROJECT}\n)+)", self.ci, re.M)
        self.assertIsNotNone(left_out)
        self.assertIsNotNone(companions)
        self.assertEqual(sorted(re.findall(PROJECT, left_out.group(1))),
                         sorted([COMPILER_TESTS, RUNTIME_PACK_TESTS, *re.findall(PROJECT, companions.group(1))]))

    def test_the_runtime_pack_lane_builds_and_tests_its_project(self):
        lane = self.ci[self.ci.index('== runtime-pack ]]; then'):self.ci.index("create-solution-filter.py")]
        self.assertIn(f"project={RUNTIME_PACK_TESTS}", lane)
        self.assertIn('dotnet build "$project"', lane)
        self.assertIn('dotnet test "$project"', lane)

    def test_the_companions_job_builds_and_tests_what_it_is_given(self):
        workflow = (ROOT / ".github" / "workflows" / "compiler-tests.yml").read_text(encoding="utf-8")
        self.assertIn('for companion in $COMPANIONS; do\n            dotnet restore "$companion"', workflow)
        self.assertIn('for project in $COMPANIONS; do\n            dotnet restore "$project"', workflow)
        self.assertEqual(2, workflow.count("COMPANIONS: ${{ inputs.companions }}"))

    def test_the_jobs_that_test_the_projects_analyze_them(self):
        """The package jobs build the same projects without the analyzers, so the test jobs must keep them on."""
        jobs = dict(re.findall(r"^  ([\w-]+):\n((?:(?:    .*)?\n)+)", self.ci, re.M))
        self.assertEqual({"package", "host-tools"}, {name for name, body in jobs.items() if "RunAnalyzers: false" in body})
        self.assertEqual(2, self.ci.count("RunAnalyzers"))
        workflow = (ROOT / ".github" / "workflows" / "compiler-tests.yml").read_text(encoding="utf-8")
        self.assertNotIn("RunAnalyzers", workflow)
        self.assertNotIn("RunAnalyzers", (ROOT / ".github" / "workflows" / "release.yml").read_text(encoding="utf-8"))
        for properties in ("Directory.Build.props", "src/Directory.Build.props", "tests/Directory.Build.props"):
            self.assertNotIn("RunAnalyzers", (ROOT / properties).read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()

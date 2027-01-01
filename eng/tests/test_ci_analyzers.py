# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


class AnalyzerTests(unittest.TestCase):
    ci = (ROOT / ".github" / "workflows" / "ci.yml").read_text(encoding="utf-8")

    def test_the_jobs_that_test_the_projects_analyze_them(self):
        """One job builds every project but four with the analyzers on; whatever else builds them may leave them off."""
        jobs = dict(re.findall(r"^  ([\w-]+):\n((?:(?:    .*)?\n)+)", self.ci, re.M))
        without = {name for name, body in jobs.items() if "RunAnalyzers: false" in body}
        # A job that builds the host tools once more may leave them off as well.
        self.assertEqual({"package", "host-tools"}, without - {"host-tools-repeat"})
        self.assertEqual(len(without), self.ci.count("RunAnalyzers: false"))
        self.assertEqual(2, self.ci.count("RunAnalyzers=false dotnet build "))
        self.assertEqual(len(without) + 2, self.ci.count("RunAnalyzers"))
        remaining = self.ci[self.ci.index('projects="$RUNNER_TEMP/remaining.slnf"'):self.ci.index("\n  compiler:\n")]
        self.assertIn('dotnet build "$projects" -c Release', remaining)
        self.assertNotIn("RunAnalyzers", remaining)
        # The four it leaves out are analyzed where they are built, whatever that job says of the rest.
        left_out = set(re.findall(r"^ +(tests/\S+\.csproj)", remaining, re.M))
        self.assertEqual(4, len(left_out))
        self.assertEqual(left_out, {
            path.relative_to(ROOT).as_posix() for folder in ("src", "tests", "tools") for path in (ROOT / folder).glob("**/*.csproj")
            if "<RunAnalyzers>true</RunAnalyzers>" in path.read_text(encoding="utf-8-sig")})
        workflow = (ROOT / ".github" / "workflows" / "compiler-tests.yml").read_text(encoding="utf-8")
        self.assertEqual(1, workflow.count("RunAnalyzers"))
        build = workflow[workflow.index("- name: Build compiler test binaries"):workflow.index("- name: Pack compiler test binaries")]
        self.assertIn("          RunAnalyzers: false\n", build)
        self.assertNotIn("RunAnalyzers", (ROOT / ".github" / "workflows" / "release.yml").read_text(encoding="utf-8"))
        for properties in ("Directory.Build.props", "src/Directory.Build.props", "tests/Directory.Build.props"):
            self.assertNotIn("RunAnalyzers", (ROOT / properties).read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()

# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


class DotnetInstallationTests(unittest.TestCase):
    ci = (ROOT / ".github" / "workflows" / "ci.yml").read_text(encoding="utf-8")

    def test_an_installation_that_may_fail_is_tried_again_by_a_step_that_may_not(self):
        steps = re.findall(r"^      - (.+\n(?:(?:        .*)?\n)+)", self.ci, re.M)
        lenient = [index for index, step in enumerate(steps)
                   if "continue-on-error" in step and "actions/setup-" in step]
        self.assertEqual(1, len(lenient))
        for index in lenient:
            self.assertIn("id: dotnet\n", steps[index])
            self.assertIn("if: steps.dotnet.outcome == 'failure'\n", steps[index + 1])
            for step in steps[index:index + 2]:
                self.assertIn("uses: actions/setup-dotnet@", step)


if __name__ == "__main__":
    unittest.main()

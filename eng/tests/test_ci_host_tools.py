# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


class HostToolsTests(unittest.TestCase):
    ci = (ROOT / ".github" / "workflows" / "ci.yml").read_text(encoding="utf-8")

    def test_each_change_repeats_the_linux_host_tools_and_a_release_needs_every_systems(self):
        validation = (ROOT / ".github" / "workflows" / "validation.yml").read_text(encoding="utf-8")

        def hosts(workflow: str, name: str) -> set[tuple[str, str]]:
            job = re.search(rf"^  {name}:\n((?:(?:    .*)?\n)+)", workflow, re.M).group(1)
            return set(re.findall(r"- runner: (\S+)\n +rid: (\S+)", job))

        built = hosts(self.ci, "host-tools")
        self.assertEqual({host for host in built if host[1].startswith("linux-")}, hosts(self.ci, "host-tools-repeat"))
        self.assertEqual(built, hosts(validation, "host-tools-repeat"))
        # A release reads the receipt, or the run as a whole.
        receipt = validation[validation.index("  qualification:\n"):]
        self.assertIn("host-tools-repeat", re.search(r"needs: \[(.*)\]", receipt).group(1))


if __name__ == "__main__":
    unittest.main()

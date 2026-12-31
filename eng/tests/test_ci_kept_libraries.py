# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]


class KeptLibrariesTests(unittest.TestCase):
    ci = (ROOT / ".github" / "workflows" / "ci.yml").read_text(encoding="utf-8")

    def test_only_ci_takes_kept_libraries_and_every_job_names_them_alike(self):
        workflows = {path.name: path.read_text(encoding="utf-8") for path in (ROOT / ".github" / "workflows").glob("*.yml")}
        found = {name: [step for step in re.findall(r"^      - (.+\n(?:(?:        .*)?\n)+)", text, re.M) if "actions/cache" in step]
                 for name, text in workflows.items()}
        self.assertEqual(8, sum(text.count("actions/cache") for text in workflows.values()))
        # What decides which libraries are built, and from what, is in the key. No other key may match.
        kept = {
            "emscripten-libraries": ("eng/toolchain.json", "eng/prepare-emscripten-system-libraries.sh",
                                     "src/NetWasm.Runtime.Pack/runtime/runtime-policy.json"),
            "native-libraries": ("eng/toolchain.json", "eng/build-app-native-libraries.sh", "eng/build-crypto-native.sh",
                                 "eng/build-compression-native.sh", "src/native/**"),
        }
        for prefix, inputs in kept.items():
            with self.subTest(prefix):
                cached = {name: [step for step in steps if f"\n            {prefix}-${{{{ runner.os }}}}" in step]
                          for name, steps in found.items()}
                self.assertEqual({"ci.yml": 3, "compiler-tests.yml": 1},
                                 {name: len(steps) for name, steps in cached.items() if steps})
                steps = [step for of_file in cached.values() for step in of_file]
                for step in steps:
                    # A release calls Validation, and Validation the compiler tests: github.workflow names the first of them.
                    self.assertRegex(step, r"\n        if: github\.workflow == 'CI'")
                    self.assertRegex(step, r"uses: actions/cache/(restore|save)@[0-9a-f]{40} # v")
                self.assertEqual(1, sum("actions/cache/save@" in step for step in steps))
                self.assertEqual(1, len({step[step.index("          path: "):].strip() for step in steps}))
                for name in inputs:
                    self.assertTrue(list(ROOT.glob(name)), name)
                    self.assertIn(f"'{name}'", steps[0])
                self.assertNotIn("restore-keys", "".join(steps))


if __name__ == "__main__":
    unittest.main()

# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest


ENG = Path(__file__).resolve().parents[1]
# Packages what the test tells it to, one line for each build.
BUILD = """
import os, sys
from pathlib import Path
arguments = dict(zip(sys.argv[1::2], sys.argv[2::2]))
contents = Path(os.environ["CONTENTS"])
first, _, rest = contents.read_text().partition(",")
contents.write_text(rest)
output = Path(arguments["--output"])
output.mkdir(parents=True, exist_ok=True)
(output / f"NetWasm.HostTools.{arguments['--rid']}.{arguments['--version']}.nupkg").write_text(first)
"""


class RepeatHostToolsPackageTests(unittest.TestCase):
    def repeat(self, *, first: str | None, builds: str, first_image: str | None, image: tuple[str, str] = ("ubuntu24", "1")):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "eng").mkdir()
            for script in ("repeat-host-tools-package.sh", "verify-host-tools-repeatability.sh"):
                shutil.copy(ENG / script, root / "eng" / script)
            (root / "eng/build-host-tools-package.py").write_text(BUILD, encoding="utf-8")
            # The scripts' python3 is the one that runs this test, on every system.
            (root / "bin").mkdir()
            python = root / "bin/python3"
            python.write_text(f'#!/bin/sh\nexec "{Path(sys.executable).as_posix()}" "$@"\n', encoding="utf-8", newline="\n")
            python.chmod(0o755)
            contents = root / "contents.txt"
            contents.write_text(builds, encoding="utf-8")
            package = root / "NetWasm.HostTools.linux-x64.1.0.0.nupkg"
            if first is not None:
                package.write_text(first, encoding="utf-8")
            result = subprocess.run(
                [shutil.which("bash"), "eng/repeat-host-tools-package.sh", "linux-x64", "1.0.0", "inputs",
                 *([] if first_image is None else [package.as_posix(), first_image])],
                cwd=root, capture_output=True, text=True, check=False, timeout=60,
                env={**os.environ, "CONTENTS": contents.as_posix(), "RUNNER_TEMP": root.as_posix(),
                     "PATH": f"{root / 'bin'}{os.pathsep}{os.environ['PATH']}",
                     "ImageOS": image[0], "ImageVersion": image[1]})
            left = [path.name for path in root.iterdir() if path.name.startswith("netwasm-host-")]
            self.assertEqual([], left)
            return result.returncode, contents.read_text(encoding="utf-8")

    def test_the_same_bytes_on_the_same_image_pass_after_one_build(self):
        self.assertEqual((0, "unused"), self.repeat(first="a", builds="a,unused", first_image="ubuntu24 1"))

    def test_other_bytes_on_the_same_image_fail_without_another_chance(self):
        code, left = self.repeat(first="a", builds="b,b", first_image="ubuntu24 1")
        self.assertNotEqual(0, code)
        self.assertEqual("b", left)

    def test_on_another_image_both_are_built_here(self):
        self.assertEqual((0, "unused"), self.repeat(first="a", builds="b,b,unused", first_image="ubuntu24 2"))

    def test_on_another_image_two_different_builds_fail(self):
        self.assertNotEqual(0, self.repeat(first="a", builds="b,c", first_image="ubuntu24 2")[0])

    def test_an_image_without_a_name_is_never_taken_for_the_same(self):
        self.assertEqual((0, "unused"), self.repeat(first="a", builds="b,b,unused", first_image=" ", image=("", "")))

    def test_without_a_first_package_both_are_built_here(self):
        self.assertEqual((0, "unused"), self.repeat(first=None, builds="a,a,unused", first_image=None))
        self.assertNotEqual(0, self.repeat(first=None, builds="a,b", first_image=None)[0])

    def test_a_missing_first_package_fails(self):
        for image in ("ubuntu24 1", "ubuntu24 2"):
            with self.subTest(image):
                self.assertNotEqual(0, self.repeat(first=None, builds="a,a", first_image=image)[0])


if __name__ == "__main__":
    unittest.main()

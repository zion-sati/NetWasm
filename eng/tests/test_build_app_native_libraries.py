# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ("build-crypto-native.sh", "build-compression-native.sh")
# Notes its start and end, and writes its own name and width into the archive.
BUILD = """#!/usr/bin/env bash
set -euo pipefail
echo "+" >> "$NOTES"
sleep 0.5
if [[ "$(basename "$0") $2" == "$FAILS" ]]; then exit 3; fi
mkdir -p "$(dirname "$4")"
echo "$(basename "$0") $2" > "$4"
echo "-" >> "$NOTES"
"""


class BuildAppNativeLibrariesTests(unittest.TestCase):
    def build(self, *arguments: str, jobs: str | None = None, fails: str = ""):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "eng").mkdir()
            for script in ("build-app-native-libraries.sh", "side-by-side.sh"):
                shutil.copy(ROOT / "eng" / script, root / "eng" / script)
            for script in SCRIPTS:
                (root / "eng" / script).write_text(BUILD, encoding="utf-8", newline="\n")
            notes = root / "notes.txt"
            notes.touch()
            environment = {**os.environ, "NOTES": notes.as_posix(), "FAILS": fails}
            environment.pop("NETWASM_COMPILE_JOBS", None)
            if jobs is not None:
                environment["NETWASM_COMPILE_JOBS"] = jobs
            result = subprocess.run(
                [shutil.which("bash"), "eng/build-app-native-libraries.sh", *arguments],
                cwd=root, capture_output=True, text=True, check=False, timeout=60, env=environment)
            running = most = 0
            for note in notes.read_text(encoding="utf-8").split():
                running += 1 if note == "+" else -1
                most = max(most, running)
            archives = {path.relative_to(root).as_posix(): path.read_text(encoding="utf-8").strip()
                        for path in root.rglob("*.a")}
            return result, archives, most

    def test_builds_each_archive_where_the_project_looks_for_it(self):
        project = (ROOT / "src/NetWasm.App.Runtime/NetWasm.App.Runtime.csproj").read_text(encoding="utf-8")
        names = {script: re.search(rf"<NetWasmApp{kind}Archive>(.+?)</", project).group(1)
                 for script, kind in zip(SCRIPTS, ("Crypto", "Compression"))}
        self.assertIn("<NetWasmAppNativeOutput>$(OutDir)native/</NetWasmAppNativeOutput>", project)
        for arguments, configuration in (((), "Release"), (("Debug",), "Debug")):
            with self.subTest(configuration):
                result, archives, _ = self.build(*arguments)
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual(
                    {f"src/NetWasm.App.Runtime/bin/{configuration}/net10.0/native/{target}/{names[script]}":
                     f"{script} {target}" for script in SCRIPTS for target in ("wasm32", "wasm64")}, archives)

    def test_runs_as_many_at_once_as_it_is_told_and_one_otherwise(self):
        self.assertEqual(1, self.build()[2])
        self.assertEqual(4, self.build(jobs="4")[2])

    def test_a_failed_build_fails_it(self):
        result, _, _ = self.build(jobs="4", fails="build-crypto-native.sh wasm64")
        self.assertEqual(3, result.returncode)
        self.assertNotIn("Built NetWasm.App.Runtime", result.stdout)

    def test_refuses_a_job_count_that_is_none(self):
        for jobs in ("0", "-1", "many"):
            with self.subTest(jobs):
                result, archives, _ = self.build(jobs=jobs)
                self.assertEqual((2, {}), (result.returncode, archives))

    def test_every_job_that_starts_it_waits_for_it_before_its_build(self):
        for path, step in ((".github/workflows/ci.yml", "dotnet build"), ("eng/build-packages.sh", "dotnet build"),
                           (".github/workflows/compiler-tests.yml", "dotnet build")):
            with self.subTest(path):
                text = (ROOT / path).read_text(encoding="utf-8")
                start = text.index("build-app-native-libraries.sh")
                wait = re.compile(r'\n *wait "\$\{?native_libraries\}?"\n').search(text, start)
                self.assertIsNotNone(wait)
                self.assertNotIn(step, text[start:wait.start()])


if __name__ == "__main__":
    unittest.main()

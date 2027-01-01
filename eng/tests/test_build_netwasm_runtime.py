# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""The archives a relocatable runtime build makes, with tools that write down what they were given."""

import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "eng" / "build-netwasm-runtime.sh"
ARCHIVES = ("runtime", "collector", "wasi", "nowasi")
# An object holds its command, without the build's own temporary folder, and an archive holds its objects in order.
TOOLS = {
    "emcc": """
if [ "$1" = --version ]; then echo "emcc (Emscripten gcc/clang-like replacement) $EMSCRIPTEN_VERSION (test)"; exit 0; fi
case "$*" in *"/$BROKEN_SOURCE "*) echo "cannot compile $BROKEN_SOURCE" >&2; exit 3 ;; esac
for output; do :; done
echo "$PWD emcc $*" | sed -E 's|[^ ]*netwasm-runtime\\.[A-Za-z0-9]+|WORK|g' > "$output"
""",
    "emar": 'archive="$2"; shift 2; cat "$@" > "$archive"\n',
    "wasm-tools": 'for output; do :; done; : > "$output"\n',
    "node": 'case "$1" in *validate-runtime-component-metadata.mjs) exit 0 ;; esac; exec "$REAL_NODE" "$@"\n',
    "upstream/bin/llvm-objcopy": 'for output; do :; done; echo metadata > "$output"\n',
}


class RelocatableRuntimeTests(unittest.TestCase):
    def build(self, jobs: str | None, *, broken: str = "none", collector: str = "compact", profile: str = "speed"):
        with tempfile.TemporaryDirectory() as directory:
            sdk = Path(directory, "sdk")
            for name, body in TOOLS.items():
                tool = sdk / name
                tool.parent.mkdir(parents=True, exist_ok=True)
                tool.write_text("#!/usr/bin/env bash\n" + body, encoding="utf-8", newline="\n")
                tool.chmod(0o755)
            for folder in ("math", "internal"):
                (sdk / "upstream/emscripten/system/lib/libc/musl/src" / folder).mkdir(parents=True)
            for source in (ROOT / "src/NetWasm.Runtime/speed-libm-sources.txt").read_text(encoding="utf-8").split("\n"):
                if source and not source.startswith("#"):
                    (sdk / "upstream/emscripten/system/lib/libc/musl/src/math" / source).touch()
            (sdk / "emsdk_env.sh").write_text(
                'export EMSDK="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"\nexport PATH="$EMSDK:$PATH"\n',
                encoding="utf-8", newline="\n")
            layout = Path(directory, "layout.json")
            layout.write_text(json.dumps({
                "schemaVersion": 3, "target": "wasm32", "applicationStaticDataEnd": 1 << 24,
                "managedExecutableEntryPoint": None, "runtimeFeatures": ["ephemeron-handles"], "nativeImports": [],
                "importModules": []}), encoding="utf-8")
            environment = {**os.environ, "NETWASM_EMSDK_ROOT": sdk.as_posix(), "BROKEN_SOURCE": broken,
                           "PATH": str(sdk) + os.pathsep + os.environ["PATH"],
                           "REAL_NODE": Path(shutil.which("node")).as_posix(),
                           "EMSCRIPTEN_VERSION": json.loads((ROOT / "eng/toolchain.json").read_text())["emscripten"]}
            environment.pop("NETWASM_COMPILE_JOBS", None)
            if jobs is not None:
                environment["NETWASM_COMPILE_JOBS"] = jobs
            outputs = {name: Path(directory, "out", f"{name}.a") for name in ARCHIVES}
            (Path(directory) / "out").mkdir()
            result = subprocess.run(
                [shutil.which("bash"), SCRIPT.as_posix(), "--runtime-layout", layout.as_posix(), "--relocatable",
                 "--collector", collector, "--native-profile", profile,
                 "--output", outputs["runtime"].as_posix(), "--collector-output", outputs["collector"].as_posix(),
                 "--wasi-output", outputs["wasi"].as_posix(), "--nowasi-output", outputs["nowasi"].as_posix()],
                capture_output=True, text=True, check=False, env=environment, timeout=300)
            written = {name: path.read_text(encoding="utf-8").replace(Path(directory).name, "TEST")
                       for name, path in outputs.items() if path.exists()}
            return result, written

    def test_compiling_side_by_side_makes_the_same_archives(self):
        first, one = self.build(None)
        second, four = self.build("4")
        self.assertEqual((0, 0), (first.returncode, second.returncode), first.stderr + second.stderr)
        self.assertEqual(set(ARCHIVES), set(one))
        self.assertEqual(one, four)
        self.assertGreater(one["runtime"].count("libm-"), 50)
        self.assertEqual(3, one["collector"].count("\n"))
        self.assertEqual(5, one["wasi"].count("\n"))

    def test_a_source_that_does_not_compile_fails_the_build_before_its_archive(self):
        for source, archive in (("runtime_abort.c", "runtime"), ("lifetime.c", "collector"),
                                ("runtime_clock_reader.c", "wasi")):
            with self.subTest(source=source):
                result, written = self.build("4", broken=source, profile="size")
                self.assertEqual(3, result.returncode, result.stderr)
                self.assertIn(f"cannot compile {source}", result.stderr)
                self.assertNotIn(archive, written)

    def test_refuses_a_number_of_jobs_that_is_none(self):
        for jobs in ("0", "-1", "four", "4 "):
            with self.subTest(jobs=jobs):
                result, written = self.build(jobs)
                self.assertEqual(2, result.returncode)
                self.assertIn("NETWASM_COMPILE_JOBS must be a positive whole number", result.stderr)
                self.assertEqual({}, written)


class CompileFlagTests(unittest.TestCase):
    def test_only_a_link_is_given_the_setting_that_only_a_link_reads(self):
        """emcc warns of it at every single source otherwise, hundreds of times in each build."""
        build = SCRIPT.read_text(encoding="utf-8")
        self.assertEqual(["emcc_args+=(-sMEMORY64=1 -sWASM_BIGINT=1)"],
                         [line.strip() for line in build.splitlines() if "WASM_BIGINT" in line])
        pack = ROOT / "src/NetWasm.Runtime.Pack/tools/regenerate-runtime-pack.sh"
        self.assertNotIn("WASM_BIGINT", pack.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()

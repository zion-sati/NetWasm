# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
import stat
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

SCRIPT = Path(__file__).parents[1] / "verify-compiler-tasks-package.py"
SPEC = importlib.util.spec_from_file_location("verify_compiler_tasks_package", SCRIPT)
MODULE = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
SPEC.loader.exec_module(MODULE)

# Stands in for dotnet. It starts nothing without the configuration of the SDK's C# compiler and the package's program.
DOTNET = """#!{python}
import sys
from pathlib import Path
if sys.argv[1] == "--version": print("11.0.1")
elif sys.argv[1] == "--list-sdks": print("10.0.4 [/other]\\n11.0.1 [/sdks]")
else:
    assert sys.argv[1:4] == ["exec", "--runtimeconfig", str(Path("/sdks/11.0.1/Roslyn/bincore/csc.runtimeconfig.json"))]
    assert Path(sys.argv[4]).read_text() == "NetWasm.FastEdits.dll" and Path(sys.argv[5]).is_dir()
    assert sys.stdin.readline() == "load\\n"
    {action}
"""


@unittest.skipIf(sys.platform == "win32", "Windows starts no script by its first line.")
class CompilerTasksPackageTests(unittest.TestCase):
    def verify(self, action: str = "print('{\"kind\":\"Loading\"}'); print('{\"kind\":\"Build\"}', flush=True); sys.stdin.read()", without: str = "") -> None:
        with tempfile.TemporaryDirectory() as root:
            package = Path(root) / "NetWasm.Compiler.Tasks.1.0.0.nupkg"
            with zipfile.ZipFile(package, "w") as archive:
                for name in MODULE.FILES - {without}:
                    archive.writestr(MODULE.TASKS + name, name)
            dotnet = Path(root) / "dotnet"
            dotnet.write_text(DOTNET.replace("{python}", sys.executable).replace("{action}", action), encoding="utf-8")
            dotnet.chmod(dotnet.stat().st_mode | stat.S_IXUSR)
            MODULE.verify(package, str(dotnet))

    def test_accepts_a_process_that_answers(self) -> None:
        self.verify()

    def test_names_a_library_that_is_not_in_the_package(self) -> None:
        with self.assertRaisesRegex(ValueError, r"1\.0\.0\.nupkg lacks Mono\.Cecil\.Rocks\.dll"):
            self.verify(without="Mono.Cecil.Rocks.dll")

    def test_rejects_a_process_that_does_not_start_or_fails(self) -> None:
        for action, said in (("sys.exit(134)", "answered '' and ended with 134"), ("print('{\"kind\":\"Loading\"}'); print('{\"kind\":\"Failed\"}')", "Failed"),
                             ("print('{\"kind\":\"Build\"}')", "Build"), ("print('{\"kind\":\"Loading\"}')", "Loading"),
                             ("print('{\"kind\":\"Loading\"}'); print('{\"kind\":\"Build\"}', flush=True); sys.exit(1)", "ended with 1")):
            with self.subTest(action=action), self.assertRaisesRegex(ValueError, said):
                self.verify(action)


if __name__ == "__main__":
    unittest.main()

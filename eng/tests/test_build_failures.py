#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import importlib.util
from pathlib import Path
import tempfile
import unittest


SCRIPT_PATH = Path(__file__).parents[1] / "build-failures.py"
SPEC = importlib.util.spec_from_file_location("build_failures", SCRIPT_PATH)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)

COMPILER_FAILURE = (
    "NETWASMCOMPILETASK : error NW1011: the compiler failed with System.NullReferenceException: no object\n"
    "     at A.B() in /src/A.cs:line 3\n"
    "     at C.D()\n"
    "  NetWasm: done\n"
    "Build FAILED.\n"
    "NETWASMCOMPILETASK : error NW1011: the compiler failed with System.NullReferenceException: no object\n"
    "    0 Warning(s)\n")


class BuildErrorsTests(unittest.TestCase):
    def test_collects_distinct_build_errors(self) -> None:
        log = "x.cs(1,1): error CS1: one\nx.cs(1,1): error CS1: one\nwarning\n"
        self.assertEqual("x.cs(1,1): error CS1: one", MODULE.build_errors(log))

    def test_a_compiler_failure_keeps_its_stack_trace(self) -> None:
        self.assertEqual(
            "NETWASMCOMPILETASK : error NW1011: the compiler failed with System.NullReferenceException: no object\n"
            "      at A.B() in /src/A.cs:line 3\n"
            "      at C.D()",
            MODULE.build_errors(COMPILER_FAILURE))

    def test_frames_msbuild_printed_with_the_error_prefix_stay_with_their_error(self) -> None:
        prefix = "/src/App.csproj(12,5): error NWSDK052: "
        failure = (
            f"{prefix}the server failed: System.InvalidOperationException: boom [/src/App.csproj]\n"
            f"{prefix}   at A.B() in /src/A.cs:line 3 [/src/App.csproj]\n"
            f"{prefix}   at C.D() [/src/App.csproj]\n")
        self.assertEqual(
            f"{prefix}the server failed: System.InvalidOperationException: boom [/src/App.csproj]\n"
            "      at A.B() in /src/A.cs:line 3\n"
            "      at C.D()",
            MODULE.build_errors(failure + "Build FAILED.\n" + failure + "    0 Warning(s)\n"))

    def test_an_error_without_a_code_keeps_its_frames(self) -> None:
        log = ("App.csproj : error : failed [/src/App.csproj]\n"
               "App.csproj : error :    at A.B() [/src/App.csproj]\n")
        self.assertEqual("App.csproj : error : failed [/src/App.csproj]\n      at A.B()", MODULE.build_errors(log))

    def test_a_log_without_errors_gives_its_end(self) -> None:
        self.assertEqual("x" * 2000, MODULE.build_errors("y" + "x" * 2000))


class KeptLogTests(unittest.TestCase):
    def test_writes_the_whole_log_where_it_is_asked(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "cell" / "build-Release.log"
            self.assertEqual(path, MODULE.kept_log(path, COMPILER_FAILURE))
            self.assertEqual(COMPILER_FAILURE, path.read_text())


if __name__ == "__main__":
    unittest.main()

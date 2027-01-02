# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import importlib.util
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock
import zipfile


SCRIPT_PATH = Path(__file__).parents[1] / "qualify-target-frameworks.py"
SPEC = importlib.util.spec_from_file_location("qualify_target_frameworks", SCRIPT_PATH)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


class ReadingTests(unittest.TestCase):
    def test_the_last_line_is_the_last_with_text(self) -> None:
        self.assertEqual("42", MODULE.last_line("one\n 42 \n\n"))
        self.assertEqual("", MODULE.last_line("\n"))

    def test_counts_only_runs_without_a_failure(self) -> None:
        self.assertEqual([1, 12], MODULE.passed_tests(
            "Passed!  - Failed:     0, Passed:     1, Skipped: 0\nPassed!  - Failed:     0, Passed:    12, Skipped: 0\n"
            "Failed!  - Failed:     1, Passed:     5, Skipped: 0\n"))

    def test_a_package_has_a_library_for_each_folder(self) -> None:
        package = io.BytesIO()
        with zipfile.ZipFile(package, "w") as entries:
            for name in ("lib/net10.0/A.dll", "lib/net10.0/A.xml", "lib/net11.0/A.dll", "tools/net9.0/A.dll"):
                entries.writestr(name, "")
        self.assertEqual({"net10.0", "net11.0"}, MODULE.netwasm_libraries(package))

    def test_the_test_framework_is_the_one_of_the_library_tests(self) -> None:
        self.assertRegex(MODULE.tested_tunit_version(), r"^\d+\.\d+\.\d+")


class StepTests(unittest.TestCase):
    def names(self, sdk: str, with_libraries: bool) -> list[str]:
        return [name for name, _ in MODULE.steps_for(MODULE.Qualification(mock.Mock()), sdk, with_libraries)]

    def test_an_older_sdk_only_says_what_it_needs(self) -> None:
        self.assertEqual(["A project for a newer framework than the SDK"], self.names("10.0.303", True))

    def test_published_packages_are_used_only_on_request(self) -> None:
        self.assertEqual({"A test project", "Published libraries"}, set(self.names("11.0.101", True)) - set(self.names("11.0.101", False)))


class WorkspaceTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.workspace = MODULE.Workspace(Path(temporary.name) / "work", Path("/candidates"), "1.2.3", "11.0.101")
        self.checks = MODULE.Qualification(self.workspace)

    def command(self, code: int, output: str) -> mock._patch:
        return mock.patch.object(MODULE.subprocess, "run", return_value=mock.Mock(returncode=code, stdout=output.encode()))

    def test_a_project_has_both_frameworks_and_the_candidate_version(self) -> None:
        self.workspace.add_netwasm("App", "code", "", MODULE.package_reference("One"), MODULE.package_reference("Two", "2.0.0"))
        project = (self.workspace.folder / "App" / "App.csproj").read_text()
        for part in ('Sdk="NetWasm.Sdk/1.2.3"', ";".join(MODULE.FRAMEWORKS), 'Include="One" Version="1.0.0"', 'Include="Two" Version="2.0.0"'):
            self.assertIn(part, project)

    def test_a_command_that_ends_otherwise_than_expected_fails(self) -> None:
        with self.command(1, "why"), self.assertRaisesRegex(MODULE.CheckFailed, "ended with 1"):
            self.workspace.run("App", "build")
        with self.command(0, "fine"), self.assertRaisesRegex(MODULE.CheckFailed, "succeeded"):
            self.workspace.fail("App", "build")
        self.assertEqual("fine", self.workspace.last_output)
        self.assertEqual("dotnet build\nwhy", (self.workspace.folder / "01-App-build.txt").read_text())

    def test_an_older_sdk_has_to_name_the_framework(self) -> None:
        with self.command(1, "error NETSDK1045: The current .NET SDK does not support targeting .NET 11.0."):
            self.checks.older_sdk()

    def test_another_error_of_an_older_sdk_fails(self) -> None:
        with self.command(1, "error NU1202"), self.assertRaisesRegex(MODULE.CheckFailed, "it takes the .NET 11 SDK"):
            self.checks.older_sdk()

    def test_a_package_that_is_too_new_is_refused_for_the_older_framework_alone(self) -> None:
        older, newer = (f"error NU1202: Package NewBuild 1.0.0 is not compatible with {framework} (.NETCoreApp)\n" for framework in MODULE.FRAMEWORKS)
        for output, holds in ((older, True), (older + newer, False), (newer, False)):
            with self.subTest(output), self.command(1, output), mock.patch.object(self.workspace, "add_netwasm"):
                if holds:
                    self.checks.older_framework()
                else:
                    with self.assertRaisesRegex(MODULE.CheckFailed, "for net10.0-netwasm alone"):
                        self.checks.older_framework()

    def test_different_programs_fail(self) -> None:
        for framework, module in zip(MODULE.FRAMEWORKS, (b"one", b"two")):
            folder = self.workspace.folder / "Same" / "bin" / "Release" / framework
            folder.mkdir(parents=True)
            (folder / "Same.wasm").write_bytes(module)
        with mock.patch.object(self.workspace, "add_netwasm"), self.command(0, ""), self.assertRaisesRegex(MODULE.CheckFailed, "the same program"):
            self.checks.same_program()


if __name__ == "__main__":
    unittest.main()

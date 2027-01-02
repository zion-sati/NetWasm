# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import importlib.util
import io
import json
import os
from pathlib import Path
import re
import sys
import tempfile
import unittest
from unittest import mock
import zipfile


SCRIPT_PATH = Path(__file__).parents[1] / "qualify-loaded-compiler.py"
SPEC = importlib.util.spec_from_file_location("qualify_loaded_compiler", SCRIPT_PATH)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


GB = 1024 ** 3
ROOT = SCRIPT_PATH.parents[1]


class TemporaryDirectoryTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)


class SettingTests(TemporaryDirectoryTests):
    def test_the_machine_cannot_turn_the_loaded_compiler_on(self) -> None:
        with mock.patch.dict(os.environ, {"NetWasmLoadedCompiler": "true", "NETWASMHOTRELOAD": "true", "NetWasmFastEdits": "true", "KEPT": "1", "DOTNET_GCHeapHardLimit": "1"}):
            environment = MODULE.Commands(self.root, self.root / "packages")._environment
        self.assertFalse({name.lower() for name in environment} & {*MODULE.SETTINGS, "dotnet_gcheaphardlimit"})
        self.assertEqual("1", environment["KEPT"])

    def test_only_the_check_of_the_switch_names_it(self) -> None:
        self.assertEqual(["-p:NetWasmLoadedCompiler=false"], re.findall(r"-p:NetWasmLoadedCompiler\w*=\w*", SCRIPT_PATH.read_text()))
        self.assertNotRegex(MODULE.WATCHED + MODULE.PROJECT, "Loaded|FastEdits")


class MachineTests(unittest.TestCase):
    def test_reads_what_the_machine_says(self) -> None:
        self.assertEqual(MODULE.Machine(8, 5, False, "/a folder/"), MODULE.Machine.parse("8 5 False /a folder/"))

    def test_the_limits_are_those_of_nwc(self) -> None:
        compiler = ROOT / "src" / "NetWasm.Compiler.Cli" / "LoadedCompilers"
        checker, memory = ((compiler / name).read_text() for name in ("MemoryRoomChecker.cs", "MachineMemory.cs"))
        self.assertIn("LeastTotal = 7 * Gigabyte;", checker)
        self.assertIn("Ordinary = Gigabyte;", checker)
        self.assertIn("Math.Max(1024L * 1024 * 1024, Total / 10)", memory)


class FrameworkTests(TemporaryDirectoryTests):
    def test_a_project_with_both_frameworks_is_watched_for_the_newer_one(self) -> None:
        commands = mock.Mock()
        commands.run.return_value = "/site"
        project = MODULE.ProjectWithBothFrameworks(self.root / "Watched", [self.root], "1.2.3", commands)
        project.edit("text")
        self.assertIn("<TargetFrameworks>net10.0-netwasm;net11.0-netwasm</TargetFrameworks>", (project.app / "App.csproj").read_text())
        self.assertIn("#if NET11_0_OR_GREATER", (project.app / "App.cs").read_text())
        self.assertEqual(("--framework", "net11.0-netwasm"), project.watch_arguments)
        with mock.patch.object(MODULE.Path, "mkdir"), mock.patch.object(MODULE.Path, "write_text"):
            project.serve()
        self.assertIn("-p:TargetFramework=net11.0-netwasm", commands.run.call_args.args)

    def test_one_project_has_every_save_built_by_dotnet_watch(self) -> None:
        project = MODULE.ProjectWithoutEdits(self.root / "Watched", [self.root], "1.2.3", mock.Mock())
        self.assertEqual(("--framework", "net11.0-netwasm", "--property:NetWasmFastEdits=false"), project.watch_arguments)
        self.assertFalse(project.has_edits_without_build)

    def test_one_is_watched_without_hot_reload(self) -> None:
        project = MODULE.ProjectWithoutHotReload(self.root / "Watched", [self.root], "1.2.3", mock.Mock())
        self.assertEqual(("--no-hot-reload", *MODULE.ProjectWithoutEdits.watch_arguments), project.watch_arguments)
        self.assertIn("<TargetFrameworks>", (project.app / "App.csproj").read_text())
        self.assertFalse(project.has_edits_without_build)

    def test_a_project_with_one_leaves_no_choice(self) -> None:
        project = MODULE.Project(self.root / "Watched", [self.root], "1.2.3", mock.Mock())
        self.assertIn("<TargetFramework>net10.0-netwasm</TargetFramework>", (project.app / "App.csproj").read_text())
        self.assertEqual((), project.watch_arguments)


class NextVersionTests(TemporaryDirectoryTests):
    def test_only_the_version_changes(self) -> None:
        packages = self.root / "packages"
        packages.mkdir()
        with zipfile.ZipFile(packages / "NetWasm.Sdk.1.2.3-ci.45.nupkg", "w") as package:
            package.writestr("NetWasm.Sdk.nuspec", "<version>1.2.3-ci.45</version>")
            program = zipfile.ZipInfo("tools/nwc")
            program.external_attr = 0o755 << 16
            package.writestr(program, "1.2.3-ci.45")
        (packages / "Other.9.0.0.nupkg").touch()
        version = MODULE.create_next_version(packages, "1.2.3-ci.45", self.root / "next")
        self.assertEqual("1.2.3-ci.41", version)
        self.assertEqual(["NetWasm.Sdk.1.2.3-ci.41.nupkg"], [file.name for file in (self.root / "next").iterdir()])
        with zipfile.ZipFile(self.root / "next" / "NetWasm.Sdk.1.2.3-ci.41.nupkg") as package:
            self.assertEqual(b"<version>1.2.3-ci.41</version>", package.read("NetWasm.Sdk.nuspec"))
            self.assertEqual(b"1.2.3-ci.45", package.read("tools/nwc"))
            self.assertEqual(0o755, package.getinfo("tools/nwc").external_attr >> 16)

    def test_a_version_that_ends_with_one_gets_another(self) -> None:
        self.assertEqual("1.2.2", MODULE.create_next_version(self.root, "1.2.1", self.root / "next"))


class LoadedCompilerTests(TemporaryDirectoryTests):
    def setUp(self) -> None:
        super().setUp()
        self.project = MODULE.Project(self.root / "Watched", [self.root], "1.2.3", MODULE.Commands(self.root, self.root))
        self.note = self.project.app / "obj" / "Debug" / "loaded-compiler.json"
        self.note.parent.mkdir(parents=True)

    def write_note(self, pid: int) -> None:
        self.note.write_text(json.dumps({"Process": {"Id": pid, "Program": "/tools/nwc"}}))

    def test_a_note_names_a_process_that_runs(self) -> None:
        self.write_note(os.getpid())
        loaded = self.project.loaded()
        self.assertEqual((os.getpid(), Path("/tools/nwc")), (loaded.pid, loaded.program))
        self.assertTrue(loaded.runs())

    def test_a_later_process_with_the_same_number_is_another(self) -> None:
        self.assertFalse(MODULE.LoadedCompiler(os.getpid(), "another start", Path("/tools/nwc")).runs())

    def test_a_note_of_a_process_that_ended_names_none(self) -> None:
        self.write_note(2 ** 22 + 1)
        self.assertIsNone(self.project.loaded())

    def test_an_unfinished_note_names_none(self) -> None:
        self.note.write_text("{")
        self.assertIsNone(self.project.loaded())

    def test_packages_that_leave_it_off_fail(self) -> None:
        self.assertIn("the packages leave it off here", self.first_start_without_one(MODULE.Machine(16 * GB, 8 * GB, True, "/tmp/")))

    def test_a_machine_that_is_too_small_fails_with_that_reason(self) -> None:
        self.assertIn(f"too little memory: {6 * GB} bytes of memory in all, {5 * GB} free",
                      self.first_start_without_one(MODULE.Machine(6 * GB, 5 * GB, True, "/tmp/")))
        self.assertIn("too little memory", self.first_start_without_one(MODULE.Machine(7 * GB, 2 * GB - 1, True, "/tmp/")))
        self.assertIn("the packages leave it off", self.first_start_without_one(MODULE.Machine(7 * GB, 2 * GB, True, "/tmp/")))

    def test_a_temporary_folder_that_is_too_long_fails_with_that_reason(self) -> None:
        self.assertIn("the temporary folder is too long for a socket in it: /long folder/",
                      self.first_start_without_one(MODULE.Machine(16 * GB, 8 * GB, False, "/long folder/")))

    def first_start_without_one(self, machine: object) -> str:
        checks = MODULE.Qualification(self.project, mock.Mock(machine=lambda _: machine), None, self.root)
        with mock.patch.object(self.project, "build"), self.assertRaises(MODULE.CheckFailed) as failure:
            checks.first_start()
        return str(failure.exception)

    def test_the_process_before_may_serve_only_the_same_nwc_and_only_by_its_own_work(self) -> None:
        loaded = MODULE.LoadedCompiler(7, "then", Path("/tools/nwc"))
        checks = MODULE.Qualification(self.project, mock.Mock(), None, self.root)
        for may_stay, before, after, passes in ((True, 1.0, 1.5, True), (True, 1.0, 1.0, False), (False, 1.0, 1.5, False)):
            used = iter([before, after, after])
            with self.subTest(may_stay=may_stay, after=after), \
                    mock.patch.object(MODULE.LoadedCompiler, "last_seen_during", return_value=1.0), \
                    mock.patch.object(MODULE.LoadedCompiler, "processor_seconds", side_effect=lambda: next(used)), \
                    mock.patch.object(self.project, "loaded", return_value=loaded):
                if passes:
                    checks._build_after(loaded, may_stay)
                else:
                    with self.assertRaises(MODULE.CheckFailed):
                        checks._build_after(loaded, may_stay)

    def test_a_process_that_still_runs_when_the_build_writes_fails(self) -> None:
        loaded = MODULE.LoadedCompiler(7, "then", Path("/tools/nwc"))
        checks = MODULE.Qualification(self.project, mock.Mock(), None, self.root)
        module = self.project.app / "bin" / "App.wasm"
        module.parent.mkdir()
        module.touch()
        os.utime(module, (1000.0, 1000.0))
        checks._require_gone_before_writing(loaded, 999.0, 900.0)
        for last_seen, start in ((1001.0, 900.0), (999.0, 1000.0)):
            with self.subTest(last_seen=last_seen, start=start), self.assertRaisesRegex(MODULE.CheckFailed, "gone before"):
                checks._require_gone_before_writing(loaded, last_seen, start)

    def test_a_process_left_by_the_switched_off_build_fails(self) -> None:
        checks = MODULE.Qualification(self.project, mock.Mock(), None, self.root)
        with mock.patch.object(self.project, "build"), mock.patch.object(MODULE, "loaded_compilers", side_effect=[set(), {7}]):
            with self.assertRaisesRegex(MODULE.CheckFailed, "leaves no process"):
                checks.switched_off()

    def test_a_copy_left_by_the_switched_off_build_fails(self) -> None:
        copies = MODULE.Copies(self.root / "nwc")
        checks = MODULE.Qualification(self.project, mock.Mock(), copies, self.root)
        with mock.patch.object(self.project, "build", side_effect=lambda _: (self.root / "nwc" / "copy").mkdir(parents=True)), \
                mock.patch.object(MODULE, "loaded_compilers", return_value=set()):
            with self.assertRaisesRegex(MODULE.CheckFailed, "no copy of nwc"):
                checks.switched_off()

    def test_switching_it_off_ends_the_one_that_runs(self) -> None:
        one, another = (MODULE.LoadedCompiler(pid, "then", Path("/tools/nwc")) for pid in (7, 8))
        checks = MODULE.Qualification(self.project, mock.Mock(), None, self.root)
        for name, last_seen, notes, processes, following, failure in (
                ("ended", 999.0, [], set(), another, None),
                ("ended too late", 1001.0, [], set(), another, "gone before"),
                ("note left", 999.0, [self.note], set(), another, "no note"),
                ("another process", 999.0, [], {8}, another, "no other process"),
                ("not another one after", 999.0, [], set(), one, "starts another")):
            with self.subTest(name), \
                    mock.patch.object(MODULE.LoadedCompiler, "last_seen_during", return_value=last_seen), \
                    mock.patch.object(MODULE.LoadedCompiler, "runs", return_value=False), \
                    mock.patch.object(MODULE, "loaded_compilers", side_effect=[{7}, processes]), \
                    mock.patch.multiple(self.project, build=mock.Mock(), first_write_since=lambda _: 1000.0, notes=lambda: notes,
                                        loaded=mock.Mock(side_effect=[one, following])):
                if failure is None:
                    checks.switched_off_while_it_runs()
                else:
                    with self.assertRaisesRegex(MODULE.CheckFailed, failure):
                        checks.switched_off_while_it_runs()

    def test_a_server_is_there_while_its_file_names_a_process_that_runs(self) -> None:
        self.assertFalse(self.project.is_served())
        for text, served in ((json.dumps({"pid": os.getpid()}), True), (json.dumps({"pid": 2 ** 22 + 1}), False), ("{", False), ("{}", False)):
            with self.subTest(text):
                self.project._server.write_text(text)
                self.assertEqual(served, self.project.is_served())
        self.project.stop_serving()
        self.project.stop_serving()
        self.assertFalse(self.project._server.exists())

    def test_a_module_without_the_edit_fails(self) -> None:
        module = self.project.app / "bin" / "App.wasm"
        module.parent.mkdir()
        module.write_bytes("first".encode("utf-16-le"))
        self.project.edit("second")
        with mock.patch.object(self.project, "_dotnet"), self.assertRaisesRegex(MODULE.CheckFailed, "'second'"):
            self.project.build()


class EditTests(TemporaryDirectoryTests):
    def setUp(self) -> None:
        super().setUp()
        self.project = MODULE.Project(self.root / "Watched", [self.root], "1.2.3", MODULE.Commands(self.root, self.root))
        self.folder = self.project.app / "obj" / "Debug" / "fast-edit"
        self.folder.mkdir(parents=True)
        self.checks = MODULE.Qualification(self.project, mock.Mock(), None, self.root)

    def test_the_last_build_is_the_one_that_its_note_names(self) -> None:
        self.assertIsNone(self.project.last_build())
        note = self.folder / "fast-edit.json"
        for text, build in ((json.dumps({"Identity": "one"}), "one"), ("{", None), ("{}", None)):
            with self.subTest(text):
                note.write_text(text)
                self.assertEqual(build, self.project.last_build())

    def test_the_process_of_the_edits_runs_while_its_note_names_one_that_does(self) -> None:
        self.assertFalse(self.project.is_editor_running())
        for pid, runs in ((os.getpid(), True), (2 ** 22 + 1, False)):
            with self.subTest(pid):
                (self.folder / "edit-process.json").write_text(json.dumps({"Id": pid}))
                self.assertEqual(runs, self.project.is_editor_running())

    def test_a_failure_shows_what_went_wrong_with_the_edits(self) -> None:
        self.assertEqual("", self.project.editor_log())
        (self.folder / "fast-edit.log").write_text("why")
        self.assertEqual("why", self.project.editor_log())

    def save(self, builds: list[str | None], runs: bool = True, shown: tuple[str, ...] = ("*.wasm", "*.patch.wasm")) -> None:
        with mock.patch.object(MODULE.time, "sleep"), mock.patch.object(MODULE, "BUILD_SECONDS", 0.01), \
                mock.patch.multiple(self.project, last_build=mock.Mock(side_effect=builds), is_editor_running=lambda: runs,
                                    has_edit=lambda modules: modules in shown):
            self.checks._save_needs_no_build()

    def test_the_second_save_needs_no_build(self) -> None:
        self.save(["one", None, "two", "two", "two"])

    def test_a_build_for_the_second_save_fails(self) -> None:
        for after in ("three", None):
            with self.subTest(after), self.assertRaisesRegex(MODULE.CheckFailed, "no build ran"):
                self.save(["one", "two", "two", after])

    def test_a_build_that_still_runs_before_it_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.CheckFailed, "no build ran"):
            self.save(["one", "two", None, None])

    def test_packages_that_leave_the_edits_off_fail(self) -> None:
        with self.assertRaisesRegex(MODULE.CheckFailed, "allows edits without one"):
            self.save([None])

    def test_no_process_for_the_edits_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.CheckFailed, "a process waits for the next save"):
            self.save(["one", "two"], runs=False)

    def test_a_patch_without_the_save_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.CheckFailed, "the page's patch"):
            self.save(["one", "two", "two"], shown=("*.wasm",))

    def test_a_first_save_that_is_no_build_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.CheckFailed, "the first save is a build"), \
                mock.patch.object(MODULE, "wait_until", lambda condition, _: 0.0 if condition() else None):
            self.save(["one", "one"])

    def test_windows_builds_a_save_and_has_no_process_for_the_edits(self) -> None:
        for shown, runs, failure in ((True, False, None), (True, True, "which are off here"), (False, False, "is built")):
            with self.subTest(failure), mock.patch.object(MODULE, "BUILD_SECONDS", 0.01), \
                    mock.patch.multiple(self.project, is_editor_running=lambda: runs, has_edit=lambda _: shown):
                if failure is None:
                    self.checks._save_is_built()
                else:
                    with self.assertRaisesRegex(MODULE.CheckFailed, failure):
                        self.checks._save_is_built()

    def watch(self, says: str, has_edits: bool) -> list[str]:
        """The saves that a dotnet watch gets which says this."""
        log, saves = self.root / "watch.txt", []
        log.write_text(says, encoding="utf-8")
        watch = mock.Mock(**{"poll.return_value": None})
        self.checks._commands.watch.return_value = (watch, log)
        loaded = mock.Mock(**{"runs.return_value": False})
        with mock.patch.object(MODULE.time, "sleep"), mock.patch.object(MODULE, "WATCH_BEGINS_SECONDS", 0.01), \
                mock.patch.object(MODULE.processes, "interrupt"), mock.patch.object(MODULE.processes, "end") as end, \
                mock.patch.multiple(self.project, clean=mock.Mock(), edit=mock.Mock(), is_served=lambda: True,
                                    is_editor_running=lambda: False, has_edits_without_build=has_edits), \
                mock.patch.multiple(self.checks, _running=lambda: loaded, _save_is_built=lambda: saves.append("built"),
                                    _save_needs_no_build=lambda: saves.append("not built")):
            try:
                self.checks.real_watch()
            finally:
                end.assert_called_once_with(watch)
                self.assertEqual(says, self.checks._commands.last_output)
        return saves

    def test_dotnet_watch_waits_for_changes_before_the_first_save(self) -> None:
        for has_edits, save in ((True, "not built"), (False, "built")):
            with self.subTest(save):
                self.assertEqual([save], self.watch("dotnet watch \u231a Waiting for changes\n", has_edits))

    def test_a_dotnet_watch_that_never_waits_for_changes_fails(self) -> None:
        with self.assertRaisesRegex(MODULE.CheckFailed, "says that it is waiting for changes"):
            self.watch("dotnet watch \u231a Loaded 3 project(s) in 0.5s.\nNow listening on: http://localhost:5080/\n", True)


class OutputTests(TemporaryDirectoryTests):
    def test_a_failure_is_shown_where_the_console_lacks_its_characters(self) -> None:
        (self.root / "NetWasm.Sdk.1.2.3.nupkg").write_bytes(b"")
        console = io.BytesIO()
        output = io.TextIOWrapper(console, encoding="cp1252")

        def fail(*_: object) -> bool:
            print("dotnet watch \U0001f525 Hot reload enabled.", flush=True)
            return False

        with mock.patch.object(sys, "argv", ["qualify", str(self.root), "1.2.3", str(self.root / "output")]), \
                mock.patch.object(sys, "stdout", output), mock.patch.object(MODULE, "qualify", fail):
            self.assertEqual(1, MODULE.main())
        self.assertIn("\U0001f525 Hot reload enabled.", console.getvalue().decode("utf-8"))


if __name__ == "__main__":
    unittest.main()

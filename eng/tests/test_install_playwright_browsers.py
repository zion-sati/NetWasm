# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import contextlib
import importlib.util
import io
from pathlib import Path
import sys
import tempfile
import time
import unittest
from unittest import mock


SPEC = importlib.util.spec_from_file_location("install_playwright_browsers",
                                              Path(__file__).resolve().parents[1] / "install-playwright-browsers.py")
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)
# Notes that it ran, then ends with the next of the codes it was given, or starts a process that outlives it.
COMMAND = """
import subprocess, sys, time
from pathlib import Path
notes, name, codes = Path(sys.argv[1]), sys.argv[2], sys.argv[3].split(",")
ran = notes.read_text().split().count(name) if notes.exists() else 0
with notes.open("a") as out: out.write(name + "\\n")
code = codes[min(ran, len(codes) - 1)]
if code == "hang":
    subprocess.run([sys.executable, "-c", "import sys,time; time.sleep(4); open(sys.argv[1], 'a').write('outlived\\\\n')", str(notes)])
sys.exit(int(code))
"""


class InstallPlaywrightBrowsersTests(unittest.TestCase):
    def install(self, npm: str, browsers: str, *, seconds: tuple[float, float] = (30, 30), wait: float = 0):
        with tempfile.TemporaryDirectory() as directory:
            notes = Path(directory) / "notes.txt"
            commands = tuple((sys.executable, "-c", COMMAND, str(notes), name, codes)
                             for name, codes in (("npm", npm), ("browsers", browsers)))
            freed, mirror = mock.Mock(), mock.Mock()
            with mock.patch.multiple(MODULE, COMMANDS=commands, ATTEMPT_SECONDS=seconds, free_the_package_lock=freed,
                                     leave_out_the_near_mirror=mirror), \
                    contextlib.redirect_stdout(io.StringIO()):
                code = MODULE.main()
            time.sleep(wait)
            for step in (freed, mirror):
                self.assertEqual(int(sys.platform == "linux" and notes.read_text().split().count("npm") == 2), step.call_count)
            return code, notes.read_text().split()

    def test_installs_once_when_that_works(self):
        self.assertEqual((0, ["npm", "browsers"]), self.install("0", "0"))

    def test_tries_once_more_after_a_failure_of_either_command(self):
        self.assertEqual((0, ["npm", "npm", "browsers"]), self.install("1,0", "0"))
        self.assertEqual((0, ["npm", "browsers", "npm", "browsers"]), self.install("0", "7,0"))

    def test_fails_after_the_second_attempt(self):
        self.assertEqual((1, ["npm", "browsers", "npm", "browsers"]), self.install("0", "7"))

    def test_installs_every_browser_and_the_system_packages_but_on_windows(self):
        for system, packages in (("linux", True), ("darwin", True), ("win32", False)):
            with self.subTest(system):
                npm, browsers = MODULE.commands(system)
                self.assertEqual(("npm", "ci"), npm[:2])
                self.assertEqual(packages, "--with-deps" in browsers)
                self.assertEqual(("chromium", "firefox", "webkit"), browsers[-3:])

    def test_an_attempt_that_hangs_is_ended_with_what_it_started(self):
        code, notes = self.install("0", "hang,0", seconds=(2, 30), wait=3.5)
        self.assertEqual((0, ["npm", "browsers", "npm", "browsers"]), (code, notes))

    def test_the_second_attempt_has_its_own_longer_limit(self):
        first, second = MODULE.ATTEMPT_SECONDS
        self.assertLess(first, second)
        given = []
        with mock.patch.multiple(MODULE, attempt=lambda seconds: given.append(seconds), free_the_package_lock=mock.Mock(),
                                 leave_out_the_near_mirror=mock.Mock()), \
                contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(1, MODULE.main())
        self.assertEqual([first, second], given)

    def test_the_near_mirror_is_left_out_where_another_one_remains(self):
        near = "http://azure.archive.ubuntu.com/ubuntu/\tpriority:1\n"
        others = "https://archive.ubuntu.com/ubuntu/\tpriority:2\nhttps://security.ubuntu.com/ubuntu/\tpriority:3\n"
        self.assertEqual(others, MODULE.without_the_near_mirror(near + others))
        for unchanged in (others, near, near + "\n", ""):
            with self.subTest(unchanged):
                self.assertEqual(unchanged, MODULE.without_the_near_mirror(unchanged))

    def test_the_list_of_mirrors_is_written_only_where_it_changes(self):
        near = "http://azure.archive.ubuntu.com/ubuntu/\tpriority:1\n"
        other = "https://archive.ubuntu.com/ubuntu/\tpriority:2\n"
        with tempfile.TemporaryDirectory() as directory:
            for name, text, written in (("both", near + other, other), ("other", other, None), ("none", None, None)):
                with self.subTest(name):
                    mirrors, run = Path(directory) / name, mock.Mock()
                    if text is not None:
                        mirrors.write_text(text, encoding="utf-8")
                    with mock.patch.object(MODULE, "MIRRORS", mirrors), mock.patch.object(MODULE.subprocess, "run", run), \
                            contextlib.redirect_stdout(io.StringIO()):
                        MODULE.leave_out_the_near_mirror()
                    self.assertEqual([] if written is None else [(["sudo", "tee", str(mirrors)], written)],
                                     [(call.args[0], call.kwargs["input"]) for call in run.call_args_list])


if __name__ == "__main__":
    unittest.main()

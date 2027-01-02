# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import importlib.util
import os
from pathlib import Path
import signal
import subprocess
import sys
import unittest
from unittest import mock


SCRIPT_PATH = Path(__file__).parents[1] / "host-processes.py"
SPEC = importlib.util.spec_from_file_location("host_processes", SCRIPT_PATH)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


class StateTests(unittest.TestCase):
    def test_reads_linux(self) -> None:
        row = "7 (a (odd) name) S 1 7 7 0 -1 4194304 1 0 0 0 150 50 0 0 20 0 1 0 98765 0"
        self.assertEqual(MODULE.ProcessState("98765", 2.0), MODULE.parse_linux_state(row, 100))
        self.assertIsNone(MODULE.parse_linux_state(row.replace(") S", ") Z"), 100))

    def test_reads_macos(self) -> None:
        self.assertEqual(MODULE.ProcessState("Sun Dec 27 23:00:00 2026", 62.52),
                         MODULE.parse_macos_state("Sun Dec 27 23:00:00 2026   1:02.52 S+\n"))
        self.assertIsNone(MODULE.parse_macos_state("Sun Dec 27 23:00:00 2026   0:00.00 Z+\n"))
        self.assertIsNone(MODULE.parse_macos_state(""))


class RunningProcessTests(unittest.TestCase):
    def test_finds_this_process(self) -> None:
        self.assertIsNotNone(MODULE.read(os.getpid()))
        self.assertEqual(MODULE.read(os.getpid()).started, MODULE.read(os.getpid()).started)
        self.assertIn("python", MODULE.command_lines()[os.getpid()].lower())

    def test_ends_a_process(self) -> None:
        # A job in the background ignores interrupts, and so would what it starts.
        self.addCleanup(signal.signal, signal.SIGINT, signal.getsignal(signal.SIGINT))
        MODULE.take_interrupts()
        for name, end in (("end", MODULE.end), ("interrupt", lambda process: MODULE.interrupt(process, spared=os.getpid()))):
            with self.subTest(name):
                process = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(60)"],
                                           stderr=subprocess.DEVNULL, **MODULE.OWN_GROUP)
                self.assertIsNotNone(MODULE.read(process.pid))
                end(process)
                process.wait(30)
                self.assertIsNone(MODULE.read(process.pid))
                end(process)

    @unittest.skipIf(MODULE.WINDOWS, "it has no process groups")
    def test_a_refused_signal_is_an_error_only_while_a_process_of_the_group_runs(self) -> None:
        process = subprocess.Popen(["sleep", "60"], **MODULE.OWN_GROUP)
        try:
            with mock.patch.object(MODULE.os, "killpg", side_effect=PermissionError):
                with self.assertRaises(PermissionError):
                    MODULE.end(process)
                os.kill(process.pid, signal.SIGKILL)
                os.waitid(os.P_PID, process.pid, os.WEXITED | os.WNOWAIT)
                MODULE.end(process)
        finally:
            process.kill()
            process.wait(30)

    @unittest.skipIf(MODULE.WINDOWS, "a process is ended there, not interrupted")
    def test_an_interrupt_reaches_all_but_the_spared_one_even_if_this_process_ignores_it(self) -> None:
        before = signal.signal(signal.SIGINT, signal.SIG_IGN)
        try:
            MODULE.take_interrupts()
            process = subprocess.Popen(["sleep", "60"], **MODULE.OWN_GROUP)
            MODULE.interrupt(process, spared=process.pid)
            self.assertIsNone(process.poll())
            MODULE.interrupt(process, spared=os.getpid())
            self.assertEqual(-signal.SIGINT, process.wait(30))
        finally:
            signal.signal(signal.SIGINT, before)


if __name__ == "__main__":
    unittest.main()

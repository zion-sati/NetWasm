# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Asks Linux, macOS and Windows about processes, and starts and ends them there."""

from __future__ import annotations

import ctypes
from dataclasses import dataclass
import os
from pathlib import Path
import signal
import subprocess
import sys


WINDOWS = os.name == "nt"
MACOS = sys.platform == "darwin"
COMMAND_SECONDS = 120
# How a process of its own group is started, so that ending it ends what it started.
OWN_GROUP = {} if WINDOWS else {"start_new_session": True}


@dataclass(frozen=True)
class ProcessState:
    # Tells a process from a later one with the same number.
    started: str
    processor_seconds: float


def parse_linux_state(text: str, ticks: int) -> ProcessState | None:
    """From /proc/<pid>/stat. A process that has ended stays there until its parent asks about it."""
    fields = text.rsplit(")", 1)[1].split()
    return None if fields[0] in "ZX" else ProcessState(fields[19], (int(fields[11]) + int(fields[12])) / ticks)


def parse_macos_state(text: str) -> ProcessState | None:
    """From `ps -o lstart= -o time= -o stat=`: Sun Dec 27 23:00:00 2026   1:02.52 S+"""
    fields = text.split()
    if len(fields) < 7 or fields[-1].startswith("Z"):
        return None
    seconds = 0.0
    for part in fields[-2].split(":"):
        seconds = seconds * 60 + float(part)
    return ProcessState(" ".join(fields[:-2]), seconds)


if WINDOWS:
    from ctypes import wintypes

    _HANDLE = wintypes.HANDLE
    _POINTER = ctypes.POINTER
    _KERNEL = ctypes.WinDLL("kernel32", use_last_error=True)
    _KERNEL.OpenProcess.restype = _HANDLE
    _KERNEL.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
    _KERNEL.WaitForSingleObject.argtypes = [_HANDLE, wintypes.DWORD]
    _KERNEL.GetProcessTimes.argtypes = [_HANDLE] + [_POINTER(ctypes.c_uint64)] * 4
    _KERNEL.GetExitCodeProcess.argtypes = [_HANDLE, _POINTER(wintypes.DWORD)]
    _KERNEL.CloseHandle.argtypes = [_HANDLE]
    _QUERY_AND_WAIT = 0x1000 | 0x100000
    _STILL_RUNS = 0x102

    def read(pid: int) -> ProcessState | None:
        process = _KERNEL.OpenProcess(_QUERY_AND_WAIT, False, pid)
        if not process:
            return None
        try:
            if _KERNEL.WaitForSingleObject(process, 0) != _STILL_RUNS:
                return None
            created, ended, kernel, user = (ctypes.c_uint64() for _ in range(4))
            _KERNEL.GetProcessTimes(process, *map(ctypes.byref, (created, ended, kernel, user)))
            return ProcessState(str(created.value), (kernel.value + user.value) / 1e7)
        finally:
            _KERNEL.CloseHandle(process)

    class _StartupInformation(ctypes.Structure):
        _fields_ = [
            ("size", wintypes.DWORD), ("reserved", wintypes.LPWSTR), ("desktop", wintypes.LPWSTR), ("title", wintypes.LPWSTR),
            *((name, wintypes.DWORD) for name in ("x", "y", "width", "height", "columns", "rows", "fill", "flags")),
            ("show", wintypes.WORD), ("more", wintypes.WORD), ("reserved2", wintypes.LPVOID),
            ("input", _HANDLE), ("output", _HANDLE), ("error", _HANDLE)]

    class _ProcessInformation(ctypes.Structure):
        _fields_ = [("process", _HANDLE), ("thread", _HANDLE), ("pid", wintypes.DWORD), ("thread_id", wintypes.DWORD)]

    def run_as_basic_user(command: str, folder: Path, seconds: int) -> int | None:
        """Runs a command line without the administrator's rights that this process has. Its exit code, or None if it did
        not end in time."""
        rights = ctypes.WinDLL("advapi32", use_last_error=True)
        rights.SaferCreateLevel.argtypes = [wintypes.DWORD, wintypes.DWORD, wintypes.DWORD, _POINTER(_HANDLE), wintypes.LPVOID]
        rights.SaferComputeTokenFromLevel.argtypes = [_HANDLE, _HANDLE, _POINTER(_HANDLE), wintypes.DWORD, wintypes.LPVOID]
        rights.CreateProcessAsUserW.argtypes = [
            _HANDLE, wintypes.LPCWSTR, wintypes.LPWSTR, wintypes.LPVOID, wintypes.LPVOID, wintypes.BOOL, wintypes.DWORD,
            wintypes.LPVOID, wintypes.LPCWSTR, wintypes.LPVOID, wintypes.LPVOID]
        user_scope, normal_user, open_level, no_window = 2, 0x20000, 1, 0x08000000
        level, token, information = _HANDLE(), _HANDLE(), _ProcessInformation()
        startup = _StartupInformation(size=ctypes.sizeof(_StartupInformation))
        if not (rights.SaferCreateLevel(user_scope, normal_user, open_level, ctypes.byref(level), None)
                and rights.SaferComputeTokenFromLevel(level, None, ctypes.byref(token), 0, None)
                and rights.CreateProcessAsUserW(
                    token, None, ctypes.create_unicode_buffer(command), None, None, False, no_window, None, str(folder),
                    ctypes.byref(startup), ctypes.byref(information))):
            raise ctypes.WinError(ctypes.get_last_error())
        try:
            if _KERNEL.WaitForSingleObject(information.process, seconds * 1000) == _STILL_RUNS:
                _end_tree(information.pid)
                return None
            code = wintypes.DWORD()
            _KERNEL.GetExitCodeProcess(information.process, ctypes.byref(code))
            return code.value
        finally:
            _KERNEL.CloseHandle(information.process)
            _KERNEL.CloseHandle(information.thread)

    def describe_rights(pid: int) -> str:
        """What Windows answers to this process about another one, and who owns what this process makes, such as a pipe."""
        process = _KERNEL.OpenProcess(_QUERY_AND_WAIT, False, pid)
        opened = "opens" if process else f"error {ctypes.get_last_error()}"
        if process:
            _KERNEL.CloseHandle(process)
        return f"process {pid}: {opened}; owner {_token_owner()}"

    def _token_owner() -> str:
        rights = ctypes.WinDLL("advapi32", use_last_error=True)
        rights.OpenProcessToken.argtypes = [_HANDLE, wintypes.DWORD, _POINTER(_HANDLE)]
        rights.GetTokenInformation.argtypes = [_HANDLE, ctypes.c_int, wintypes.LPVOID, wintypes.DWORD, _POINTER(wintypes.DWORD)]
        rights.ConvertSidToStringSidW.argtypes = [wintypes.LPVOID, _POINTER(wintypes.LPWSTR)]
        _KERNEL.GetCurrentProcess.restype = _HANDLE
        query, owner = 0x8, 4
        token, length, text = _HANDLE(), wintypes.DWORD(), wintypes.LPWSTR()
        found = ctypes.create_string_buffer(256)
        if not (rights.OpenProcessToken(_KERNEL.GetCurrentProcess(), query, ctypes.byref(token))
                and rights.GetTokenInformation(token, owner, found, len(found), ctypes.byref(length))
                and rights.ConvertSidToStringSidW(ctypes.cast(found, _POINTER(wintypes.LPVOID))[0], ctypes.byref(text))):
            return f"error {ctypes.get_last_error()}"
        return str(text.value)

    def _end_tree(pid: int) -> None:
        subprocess.run(["taskkill", "/T", "/F", "/PID", str(pid)], capture_output=True, timeout=COMMAND_SECONDS, check=False)

    def end(process: subprocess.Popen[bytes]) -> None:
        """Ends a process and what it started."""
        _end_tree(process.pid)

    def interrupt(process: subprocess.Popen[bytes], spared: int) -> None:
        """Ends it; the spared process is none that it still has."""
        end(process)

    def take_interrupts() -> None:
        """Nothing to do: a process is ended there."""
else:
    def read(pid: int) -> ProcessState | None:
        if MACOS:
            listed = subprocess.run(
                ["ps", "-o", "lstart=", "-o", "time=", "-o", "stat=", "-p", str(pid)], capture_output=True, text=True,
                env={**os.environ, "LC_ALL": "C"}, timeout=COMMAND_SECONDS, check=False)
            return parse_macos_state(listed.stdout)
        try:
            return parse_linux_state(Path(f"/proc/{pid}/stat").read_text(), os.sysconf("SC_CLK_TCK"))
        except OSError:
            return None

    def _members(group: int) -> list[int]:
        listed = subprocess.run(["ps", "-A", "-o", "pid=", "-o", "pgid="], capture_output=True, text=True,
                                timeout=COMMAND_SECONDS, check=True).stdout
        return [pid for pid, its_group in (map(int, line.split()) for line in listed.splitlines()) if its_group == group]

    def end(process: subprocess.Popen[bytes]) -> None:
        """Ends a process and what it started."""
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        except PermissionError:
            # The answer of macOS too when all in the group have ended and nobody has waited for them yet.
            if any(read(pid) is not None for pid in _members(process.pid)):
                raise

    def interrupt(process: subprocess.Popen[bytes], spared: int) -> None:
        """What Ctrl+C does in a terminal, but the spared process has to notice the end of the others by itself."""
        for pid in _members(process.pid):
            if pid != spared:
                try:
                    os.kill(pid, signal.SIGINT)
                except ProcessLookupError:
                    pass

    def take_interrupts() -> None:
        """What this process starts from now on ends by Ctrl+C, also when a shell started this one in the background: then it
        ignores Ctrl+C, and hands that on."""
        signal.signal(signal.SIGINT, signal.default_int_handler)


def command_lines() -> dict[int, str]:
    """The command line of every process."""
    command = (["powershell", "-NoProfile", "-Command",
                "Get-CimInstance Win32_Process | ForEach-Object { '{0} {1}' -f $_.ProcessId, $_.CommandLine }"]
               if WINDOWS else ["ps", "-A", "-ww", "-o", "pid=", "-o", "args="])
    listed = subprocess.run(command, capture_output=True, text=True, errors="replace", timeout=COMMAND_SECONDS, check=True).stdout
    rows = (line.split(None, 1) for line in listed.splitlines())
    return {int(row[0]): row[1] for row in rows if len(row) == 2 and row[0].isdigit()}


if __name__ == "__main__":
    # For a user with other rights than the process that asks for it.
    print(describe_rights(int(sys.argv[1])))

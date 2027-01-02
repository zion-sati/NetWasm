#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Installs the pinned Playwright's browsers and, but for Windows, the system packages they need, in at most two attempts.

On Windows Server the only one is Media Foundation, a Windows feature that takes two to three minutes to install where
all the browsers take half a minute. The fixtures play no media, and a browser that cannot start without it fails them.

A stalled apt mirror can hold an install for as long as a job may run, so each attempt has its own limit. The first one's
is short: an install takes one to three minutes, and a new attempt is over a stall sooner than waiting is. The second one
leaves out the mirror of GitHub's Linux machines: it is near the machine, and where it is slow, it is slow for every attempt
on that machine. Its limit is long, for a mirror that is farther away.
"""

from __future__ import annotations

import os
from pathlib import Path
import shutil
import signal
import subprocess
import sys
import time

ROOT = Path(__file__).resolve().parents[1]
ATTEMPT_SECONDS = (5 * 60, 12 * 60)
MIRRORS = Path("/etc/apt/apt-mirrors.txt")
NEAR_MIRROR = "://azure.archive.ubuntu.com/"


def commands(system: str) -> tuple[tuple[str, ...], ...]:
    dependencies = () if system == "win32" else ("--with-deps",)
    return (("npm", "ci", "--ignore-scripts", "--no-audit", "--no-fund"),
            ("npx", "--no-install", "playwright", "install", *dependencies, "chromium", "firefox", "webkit"))


COMMANDS = commands(sys.platform)


def end(process: subprocess.Popen) -> None:
    """Ends a command and what it started, but for what it started as root."""
    if os.name == "nt":
        subprocess.run(["taskkill", "/T", "/F", "/PID", str(process.pid)], capture_output=True, check=False)
    else:
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except (ProcessLookupError, PermissionError):
            pass
    process.kill()
    process.wait()


def attempt(seconds: float) -> bool:
    deadline = time.monotonic() + seconds
    for name, *arguments in COMMANDS:
        # npm is a .cmd file on Windows, which only its whole path names.
        process = subprocess.Popen([shutil.which(name) or name, *arguments], cwd=ROOT, stdin=subprocess.DEVNULL,
                                   start_new_session=os.name != "nt")
        try:
            code = process.wait(max(0, deadline - time.monotonic()))
        except subprocess.TimeoutExpired:
            end(process)
            print(f"{name} did not end in time.", flush=True)
            return False
        if code != 0:
            print(f"{name} failed with exit code {code}.", flush=True)
            return False
    return True


def free_the_package_lock() -> None:
    """Playwright starts apt-get as root, which outlives an attempt that ran out of time and keeps the package lock.
    Packages it had downloaded are used again."""
    subprocess.run(["sudo", "pkill", "-x", "apt-get"], check=False)
    deadline = time.monotonic() + 120
    while subprocess.run(["pgrep", "-x", "apt-get|dpkg"], stdout=subprocess.DEVNULL, check=False).returncode == 0:
        if time.monotonic() > deadline:
            print("apt-get or dpkg still runs.", flush=True)
            break
        time.sleep(1)
    subprocess.run(["sudo", "dpkg", "--configure", "-a"], check=False)


def without_the_near_mirror(mirrors: str) -> str:
    """The list of mirrors without the near one, or as it is where that would leave none."""
    others = "".join(line for line in mirrors.splitlines(keepends=True) if NEAR_MIRROR not in line)
    return others if "://" in others else mirrors


def leave_out_the_near_mirror() -> None:
    if not MIRRORS.is_file():
        return
    mirrors = MIRRORS.read_text(encoding="utf-8")
    others = without_the_near_mirror(mirrors)
    if others != mirrors:
        print("The second attempt leaves out the Azure mirror of Ubuntu's packages.", flush=True)
        subprocess.run(["sudo", "tee", str(MIRRORS)], input=others, text=True, stdout=subprocess.DEVNULL, check=False)


def main() -> int:
    first, second = ATTEMPT_SECONDS
    if attempt(first):
        return 0
    print("Trying to install the browsers once more.", flush=True)
    if sys.platform == "linux":
        free_the_package_lock()
        leave_out_the_near_mirror()
    return 0 if attempt(second) else 1


if __name__ == "__main__":
    raise SystemExit(main())

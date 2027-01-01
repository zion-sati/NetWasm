#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Runs dotnet test and says every minute how many tests have ended, where it alone says nothing until all have.

usage: run-tests-with-progress.py [--listing FILE --plan FILE] -- dotnet test ...

It passes everything on but the lines of single passed tests, which it counts, and ends with the command's exit code.
With a shard's plan and the listing it was made from, it also says how many tests there are.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import re
import subprocess
import sys
import threading
import time

sys.path.insert(0, str(Path(__file__).resolve().parent))
from progress import spell_time  # noqa: E402

# What the console logger writes for each test, whose name may hold anything.
ENDED = re.compile(r"  (Passed|Failed|Skipped) \S.* \[(?:< )?\d[\d., a-z]*\]\s*$")


class Counts:
    def __init__(self, total: int | None):
        self._total = total
        self._began = time.monotonic()
        self.ended = {"Passed": 0, "Failed": 0, "Skipped": 0}

    def describe(self) -> str:
        ended = sum(self.ended.values())
        of = "" if self._total is None else f" of about {self._total:,} ({min(100, 100 * ended // max(1, self._total))}%)"
        return f"Tests: {ended:,}{of} ended, {self.ended['Failed']} failed, {spell_time(time.monotonic() - self._began)} so far"


def count_planned(listing: Path, plan: Path) -> int:
    """The listed cases of every method the shard runs whole, and one for every case it runs by its name."""
    cases: dict[str, int] = {}
    for line in listing.read_text(encoding="utf-8").splitlines():
        method = line.strip().split("(", 1)[0]
        cases[method] = cases.get(method, 0) + 1
    return sum(cases.get(item["method"], 1) if item["displayName"] is None else 1
               for item in json.loads(plan.read_text(encoding="utf-8"))["items"])


def run(command: list[str], total: int | None, seconds: float) -> int:
    counts = Counts(total)
    over = threading.Event()

    def tell() -> None:
        while not over.wait(seconds):
            print(counts.describe(), flush=True)

    teller = threading.Thread(target=tell, daemon=True)
    with subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                          errors="replace") as process:
        teller.start()
        for line in process.stdout:
            ended = ENDED.match(line)
            if ended:
                counts.ended[ended.group(1)] += 1
            if not ended or ended.group(1) != "Passed":
                print(line, end="", flush=True)
    over.set()
    teller.join()
    print(counts.describe(), flush=True)
    return process.returncode


def main() -> int:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--listing", type=Path)
    parser.add_argument("--plan", type=Path)
    parser.add_argument("--seconds", type=float, default=60)
    parser.add_argument("command", nargs="+")
    arguments = parser.parse_args()
    total = None
    if arguments.plan and arguments.listing:
        try:
            total = count_planned(arguments.listing, arguments.plan)
        except (OSError, ValueError, KeyError, TypeError) as error:
            print(f"The number of tests is not known: {error}", flush=True)
    return run([*arguments.command, "--logger", "console;verbosity=normal"], total, arguments.seconds)


if __name__ == "__main__":
    raise SystemExit(main())

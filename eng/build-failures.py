#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""What a qualification script reports of a failed build or run, shared by the scripts that load it.

A report names a failure's errors, and the failed step's whole output stays in a file beside its project: a
failure that does not happen again on a rerun is then still diagnosable from what the first run printed."""

from __future__ import annotations

from pathlib import Path
import re


# Lines that continue an error: the frames of an exception's stack trace, which nwc writes after a compiler
# failure's NW1011 line and the build logs as messages.
CONTINUATIONS = ("at ", "---> ", "--- End of")

# MSBuild's console logger prints each line of a multi-line error with the error's prefix and its project after it.
PROJECT_SUFFIX = re.compile(r" \[[^\]]+\]$")


def error_text(line: str) -> str:
    """An error line's message, without its "file(line,col): error CODE:" prefix or its project."""
    after = line.split(": error ", 1)[1]
    text = after.split(": ", 1)[1] if ": " in after else after
    return PROJECT_SUFFIX.sub("", text).strip()


def build_errors(log: str) -> str:
    """The build's distinct errors, each with the lines that continue it, or the end of its log."""
    entries: list[list[str]] = []
    current: list[str] | None = None
    for line in log.splitlines():
        stripped = line.strip()
        if ": error " in line:
            text = error_text(line)
            # A frame of the error before it, which MSBuild printed with the error's prefix.
            if current is not None and text.startswith(CONTINUATIONS):
                current.append(text)
                continue
            current = [stripped]
            entries.append(current)
        elif current is not None and stripped.startswith(CONTINUATIONS):
            current.append(stripped)
        else:
            current = None
    # The build's summary repeats each error, sometimes without what continues it, so each keeps its longest form.
    errors: dict[str, list[str]] = {}
    for entry in entries:
        if len(entry) > len(errors.get(entry[0], [])):
            errors[entry[0]] = entry
    return "\n    ".join(["\n      ".join(errors[key]) for key in sorted(errors)][:10] or [log[-2000:]])


def kept_log(path: Path, log: str) -> Path:
    """Writes a failed step's whole output to path, for the report to name."""
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(log)
    return path

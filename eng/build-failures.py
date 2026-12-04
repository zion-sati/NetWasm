#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""What a qualification script reports of a failed build or run, shared by the scripts that load it.

A report names a failure's errors, and the failed step's whole output stays in a file beside its project: a
failure that does not happen again on a rerun is then still diagnosable from what the first run printed."""

from __future__ import annotations

from pathlib import Path


# Lines that continue an error: the frames of an exception's stack trace, which nwc writes after a compiler
# failure's NW1011 line and the build logs as messages.
CONTINUATIONS = ("at ", "---> ", "--- End of")


def build_errors(log: str) -> str:
    """The build's distinct errors, each with the lines that continue it, or the end of its log."""
    lines = log.splitlines()
    # The build's summary repeats each error line without what continues it, so each error keeps its longest form.
    errors: dict[str, list[str]] = {}
    for index, line in enumerate(lines):
        if ": error " not in line:
            continue
        entry = [line.strip()]
        for following in lines[index + 1:]:
            if not following.strip().startswith(CONTINUATIONS):
                break
            entry.append(following.strip())
        if len(entry) > len(errors.get(entry[0], [])):
            errors[entry[0]] = entry
    return "\n    ".join(["\n      ".join(errors[key]) for key in sorted(errors)][:10] or [log[-2000:]])


def kept_log(path: Path, log: str) -> Path:
    """Writes a failed step's whole output to path, for the report to name."""
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(log)
    return path

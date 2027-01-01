#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Writes a table of a run's jobs, the longest first, from what GitHub's API says of them.

usage: gh api --paginate --slurp repos/OWNER/REPO/actions/runs/ID/attempts/N/jobs | summarize-ci-times.py
"""

from __future__ import annotations

from datetime import datetime
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from progress import spell_time  # noqa: E402


def moment(text: str) -> datetime:
    return datetime.fromisoformat(text.replace("Z", "+00:00"))


def seconds(item: dict) -> float:
    return (moment(item["completed_at"]) - moment(item["started_at"])).total_seconds()


def summarize(pages: list[dict]) -> str:
    jobs = [job for page in pages for job in page["jobs"]
            if job["started_at"] and job["completed_at"] and job["conclusion"] != "skipped"]
    if not jobs:
        return "No job has ended yet.\n"
    first = min(moment(job["started_at"]) for job in jobs)
    last = max(moment(job["completed_at"]) for job in jobs)
    lines = [
        "### Where the time went", "",
        f"{len(jobs)} jobs took {spell_time((last - first).total_seconds())} from the first start to the last end, and "
        f"{spell_time(sum(map(seconds, jobs)))} of machine time together.", "",
        "| Job | Started after | Time | Longest step | Result |", "|---|---:|---:|---|---|"]
    for job in sorted(jobs, key=seconds, reverse=True):
        steps = [step for step in job.get("steps") or [] if step.get("started_at") and step.get("completed_at")]
        longest = max(steps, key=seconds, default=None)
        step = "" if longest is None else f"{longest['name']} ({spell_time(seconds(longest))})"
        cells = (job["name"], spell_time((moment(job["started_at"]) - first).total_seconds()), spell_time(seconds(job)),
                 step, job["conclusion"])
        lines.append("| " + " | ".join(cell.replace("|", "\\|") for cell in cells) + " |")
    return "\n".join(lines) + "\n"


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stdout.write(summarize(json.load(sys.stdin)))

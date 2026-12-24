#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Report the changes .NET shipped in a release that NetWasm's copies of its source lack.

The ports are taken from one dotnet/runtime commit. What a .NET release ships is built from the dotnet/dotnet repository, whose
release tags hold servicing and security changes the dotnet/runtime tags can lack. Every source file that differs between
the two is compared, line by line and without comments or spacing, with the files of the same name in src that resemble it.
eng/shipped-source-accepted.json holds the copies that differ on purpose: the shipped file's blob, so that a later change to it
is reported again, and the reason. Exit code 1 means a copy lacks a change; a source that cannot be read stops the run.
GITHUB_TOKEN, when set, is sent to api.github.com only.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
import urllib.request
from collections import defaultdict
from collections.abc import Callable
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path, PurePosixPath


Fetch = Callable[[str], bytes]
API = "https://api.github.com/repos/"
RAW = "https://raw.githubusercontent.com/"
RELEASES = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json"
BASE = "dotnet/runtime", "deae2e32bf0e018e09d64597b7c59b62b73bb3ce", ""
ROOTS = ["src/libraries", "src/native", "src/coreclr/System.Private.CoreLib", "src/coreclr/nativeaot"]
SOURCES = (".cs", ".c", ".h")
NOT_SHIPPED = {"tests", "ref", "gen", "Fuzzing"}
NOT_OURS = {"bin", "obj"}
# A file of the same name with fewer lines in common with either version is another file.
RESEMBLANCE = 0.35


def fetch(url: str) -> bytes:
    headers = {"User-Agent": "NetWasm-security-check"}
    if url.startswith(API) and os.environ.get("GITHUB_TOKEN"):
        headers["Authorization"] = f"Bearer {os.environ['GITHUB_TOKEN']}"
    with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=60) as response:
        return response.read()


def tree(side: tuple[str, str, str], path: str, recursive: bool, read: Fetch) -> dict[str, tuple[str, str]]:
    repository, revision, prefix = side
    url = f"{API}{repository}/git/trees/{revision}:{prefix}{path}{'?recursive=1' if recursive else ''}"
    listed = json.loads(read(url))
    if listed["truncated"]:
        raise ValueError(f"GitHub cut the listing of {path} short.")
    return {f"{path}/{item['path']}": (item["type"], item["sha"]) for item in listed["tree"]}


def is_source(path: str) -> bool:
    return path.endswith(SOURCES) and NOT_SHIPPED.isdisjoint(PurePosixPath(path).parts)


def changed_files(shipped: tuple[str, str, str], roots: list[str], read: Fetch) -> dict[str, tuple[str, bool]]:
    """The shipped source files that differ from the base: each one's blob, and whether the base has the file."""
    found = {}
    folders = []
    for root in roots:
        before, after = tree(BASE, root, False, read), tree(shipped, root, False, read)
        for path, (kind, identity) in after.items():
            if before.get(path) == (kind, identity):
                continue
            if kind == "tree":
                folders.append((path, path in before))
            elif is_source(path):
                found[path] = identity, path in before

    def inside(folder: tuple[str, bool]) -> dict[str, tuple[str, bool]]:
        path, existed = folder
        before = tree(BASE, path, True, read) if existed else {}
        return {name: (identity, name in before) for name, (kind, identity) in tree(shipped, path, True, read).items()
                if kind == "blob" and is_source(name) and before.get(name) != (kind, identity)}

    with ThreadPoolExecutor(8) as workers:
        for part in workers.map(inside, folders):
            found |= part
    return found


def lines(text: bytes) -> list[str]:
    stripped = (re.sub(r"\s+", "", line.split("//")[0]) for line in text.decode("utf-8-sig", "replace").split("\n"))
    return [line for line in stripped if len(line) > 3]


def copies(source_root: Path) -> dict[str, list[Path]]:
    found = defaultdict(list)
    for path in sorted((source_root / "src").rglob("*")):
        if path.suffix in SOURCES and NOT_OURS.isdisjoint(path.relative_to(source_root).parts):
            found[path.name].append(path)
    return found


def missing(ours: list[str], before: list[str], after: list[str]) -> str | None:
    have, old, new = set(ours), set(before), set(after)
    if len(have & (old | new)) < RESEMBLANCE * max(1, len(have)):
        return None
    added, removed = new - old, old - new
    lacking, left = added - have, removed & have
    if not lacking and not left:
        return None
    return f"lacks {len(lacking)} of {len(added)} new lines, keeps {len(left)} of {len(removed)} removed ones"


def check(source_root: Path, shipped: tuple[str, str, str], roots: list[str], read: Fetch) -> tuple[list[str], int]:
    accepted = json.loads((source_root / "eng/shipped-source-accepted.json").read_text(encoding="utf-8"))
    ours = copies(source_root)
    changed = changed_files(shipped, roots, read)
    copied = {path: state for path, state in changed.items() if PurePosixPath(path).name in ours}

    def text(side: tuple[str, str, str], path: str) -> list[str]:
        repository, revision, prefix = side
        return lines(read(f"{RAW}{repository}/{revision}/{prefix}{path}"))

    def compare(item: tuple[str, tuple[str, bool]]) -> list[tuple[str, str, str]]:
        path, (identity, existed) = item
        before, after = text(BASE, path) if existed else [], text(shipped, path)
        states = ((copy, missing(lines(copy.read_bytes()), before, after)) for copy in ours[PurePosixPath(path).name])
        return [(copy.relative_to(source_root).as_posix(), identity, f"{state} of {path}") for copy, state in states if state]

    with ThreadPoolExecutor(8) as workers:
        lacking = [item for part in workers.map(compare, sorted(copied.items())) for item in part]
    problems = [f"{copy}: {state}" for copy, identity, state in lacking
                if accepted.get(copy, {}).get("shipped") != identity]
    known = {(copy, identity) for copy, identity, _ in lacking}
    problems += [f"eng/shipped-source-accepted.json: {copy} no longer differs from that shipped file; remove or review it"
                 for copy, entry in sorted(accepted.items()) if (copy, entry["shipped"]) not in known]
    return problems, len(changed)


def main(arguments: list[str], read: Fetch = fetch) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--source-root", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--sdk", help="the .NET SDK version whose sources to compare with; the latest release by default")
    options = parser.parse_args(arguments)
    sdk = options.sdk or json.loads(read(RELEASES))["latest-sdk"]
    problems, changed = check(options.source_root, ("dotnet/dotnet", f"v{sdk}", "src/runtime/"), ROOTS, read)
    for problem in problems:
        print(problem)
    print(f"{len(problems)} to look at. .NET SDK {sdk} ships {changed} source files that differ from the ports' base.")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

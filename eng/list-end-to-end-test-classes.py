#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Names the compiler test classes that compile whole programs, one per line.

usage: list-end-to-end-test-classes.py <dotnet test --list-tests output> <eng/compiler-gc-stress-classes.txt>

They are the classes named ...CompilationTests and those that compile and run corpus programs, which the GC stress list
holds (each class that takes a CorrectnessTestRunner).
"""

from __future__ import annotations

from pathlib import Path
import sys


TEST_NAMESPACE = "NetWasm.Compiler.Tests."
SUFFIX = "CompilationTests"


def end_to_end_classes(listing: list[str], corpus_classes: list[str]) -> list[str]:
    corpus = {line.strip() for line in corpus_classes if line.strip() and not line.lstrip().startswith("#")}
    methods = {line.strip().split("(", 1)[0] for line in listing if line.startswith("    " + TEST_NAMESPACE)}
    classes = {method.rsplit(".", 1)[0].split("+", 1)[0] for method in methods}
    selected = sorted(name for name in classes if name.endswith(SUFFIX) or name in corpus)
    if not selected:
        raise ValueError("The test listing names no end-to-end test classes.")
    return selected


def main(arguments: list[str]) -> int:
    if len(arguments) != 2:
        print("usage: list-end-to-end-test-classes.py <test listing> <corpus class list>", file=sys.stderr)
        return 2
    listing, corpus = (Path(argument).read_text(encoding="utf-8").splitlines() for argument in arguments)
    print("\n".join(end_to_end_classes(listing, corpus)))
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))

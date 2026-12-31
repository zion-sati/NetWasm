#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Writes a solution filter naming every project of a solution but the ones that another CI job builds and tests."""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ElementTree


def remaining_projects(solution: Path, without: list[str]) -> list[str]:
    listed = [project.attrib["Path"].replace("\\", "/")
              for project in ElementTree.parse(solution).getroot().iter("Project")]
    unknown = sorted(set(without) - set(listed))
    if unknown:
        raise ValueError(f"{solution} does not name {', '.join(unknown)}.")
    projects = [path for path in listed if path not in without]
    if not projects:
        raise ValueError(f"{solution} names no other project.")
    return projects


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("solution", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--without", nargs="+", required=True, metavar="PROJECT",
                        help="project to leave out, spelled as the solution does")
    args = parser.parse_args()
    try:
        projects = remaining_projects(args.solution, args.without)
    except (OSError, ValueError, KeyError, ElementTree.ParseError) as error:
        parser.error(str(error))
    args.output.write_text(
        json.dumps({"solution": {"path": str(args.solution.resolve()), "projects": projects}}, indent=2) + "\n",
        encoding="utf-8")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Fails a test shard that did not run exactly what its plan selected.

create-compiler-test-shard-filter.py --plan-output records the shard's
selection: whole test methods, and single cases of the theories it splits. A
filter that matches less than it should, such as a display name VSTest cannot
select, would otherwise drop those tests from the run without a failure; one
that matches more runs tests another shard runs too, which can take a shard past
its time limit.

usage: check-compiler-test-shard.py <plan.json> <results.trx>..."""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys
import xml.etree.ElementTree as ElementTree

TRX_NAMESPACE = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"


def load_plan(path: Path) -> list[tuple[str, str | None]]:
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        raise ValueError(f"Cannot read the shard plan: {error}") from error
    items = value.get("items") if isinstance(value, dict) else None
    if not isinstance(items, list) or not items:
        raise ValueError("The shard plan selects nothing.")
    plan = []
    for item in items:
        method = item.get("method") if isinstance(item, dict) else None
        display_name = item.get("displayName") if isinstance(item, dict) else None
        if not isinstance(method, str) or not (display_name is None or isinstance(display_name, str)):
            raise ValueError(f"Invalid shard plan item: {item!r}")
        plan.append((method, display_name))
    return plan


def load_results(paths: list[Path]) -> set[str]:
    names: set[str] = set()
    for path in paths:
        try:
            root = ElementTree.parse(path).getroot()
        except (OSError, ElementTree.ParseError) as error:
            raise ValueError(f"Cannot read test results {path}: {error}") from error
        names.update(
            result.get("testName", "")
            for result in root.iter(f"{TRX_NAMESPACE}UnitTestResult")
        )
    return names


# What a listing ends a name with that it has cut off; results have the whole name.
SHORTENED = "···"


def is_case(result: str, planned: str) -> bool:
    return result == planned or planned.endswith(SHORTENED) and result.startswith(planned.removesuffix(SHORTENED))


def missing_items(
    plan: list[tuple[str, str | None]], results: set[str]
) -> list[str]:
    """The planned methods and cases without a result.

    A whole method ran when any of its results did: xUnit lists a theory whose
    data it cannot serialize as one test and reports each row it runs.
    """
    missing = []
    for method, display_name in plan:
        if display_name is not None:
            if display_name not in results and not any(is_case(name, display_name) for name in results):
                missing.append(display_name)
        elif not any(name == method or name.startswith(f"{method}(") for name in results):
            missing.append(method)
    return missing


def unplanned_results(
    plan: list[tuple[str, str | None]], results: set[str]
) -> list[str]:
    """The results the plan does not select, which another shard runs as well."""
    cases = {display_name for _, display_name in plan if display_name is not None}
    methods = {method for method, display_name in plan if display_name is None}
    shortened = [name for name in cases if name.endswith(SHORTENED)]
    return sorted(
        name for name in results
        if name not in cases and name.split("(", 1)[0] not in methods and not any(is_case(name, case) for case in shortened)
    )


def report(heading: str, names: list[str]) -> None:
    print(heading, file=sys.stderr)
    for name in names[:20]:
        print(f"  {name}", file=sys.stderr)
    if len(names) > 20:
        print(f"  and {len(names) - 20} more", file=sys.stderr)


def main() -> int:
    parser = argparse.ArgumentParser(description="Check that a test shard ran its whole plan.")
    parser.add_argument("plan", type=Path)
    parser.add_argument("results", type=Path, nargs="+")
    args = parser.parse_args()
    try:
        plan, results = load_plan(args.plan), load_results(args.results)
    except ValueError as error:
        parser.error(str(error))
    missing = missing_items(plan, results)
    unplanned = unplanned_results(plan, results)
    if missing:
        report(f"The shard did not run {len(missing)} of the tests its filter selects:", missing)
    if unplanned:
        report(
            f"The shard ran {len(unplanned)} tests its plan does not select, which another shard runs too:",
            unplanned,
        )
    return 1 if missing or unplanned else 0


if __name__ == "__main__":
    raise SystemExit(main())

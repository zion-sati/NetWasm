#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import argparse
from collections import Counter
from dataclasses import dataclass
from typing import Callable
import json
import math
from pathlib import Path
import sys
from urllib.parse import quote
import xml.etree.ElementTree as ElementTree


TEST_NAMESPACE = "NetWasm.Compiler.Tests."
DEFAULT_SPLIT_THRESHOLD_SECONDS = 300.0
# xUnit runs a class's tests one after another, and as many classes at once as
# the host has processors. GitHub's standard Linux runners have four.
DEFAULT_PARALLEL_LANES = 4
# VSTest's filter operators and its escape character, each of which a backslash escapes.
FILTER_SPECIAL_CHARACTERS = frozenset("()&|=!~\\")
# What a listing ends a name with that it has cut off at LISTED_LENGTH, the closing parenthesis of a case's arguments
# included. Test results have the whole name.
SHORTENED = "···"
LISTED_LENGTH = 447


@dataclass(frozen=True)
class ShardItem:
    method_name: str
    display_name: str | None
    cases: int
    weight: float


def parse_test_cases(
    lines: list[str], namespace: str = TEST_NAMESPACE
) -> dict[str, list[str]]:
    cases: dict[str, list[str]] = {}
    for line in lines:
        if not line.startswith("    "):
            continue

        display_name = line.strip()
        if not display_name.startswith(namespace):
            continue

        qualified_method = display_name.split("(", 1)[0]
        if "." not in qualified_method:
            continue

        cases.setdefault(qualified_method, []).append(display_name)

    if not cases:
        raise ValueError(f"The test listing contained no {namespace.rstrip('.')} tests.")

    return cases


def load_class_list(path: Path) -> frozenset[str]:
    """Reads one fully qualified test class per line; # starts a comment."""
    try:
        lines = path.read_text(encoding="utf-8").splitlines()
    except (OSError, UnicodeError) as error:
        raise ValueError(f"Cannot read the test class list: {error}") from error
    classes = [line.strip() for line in lines if line.strip() and not line.lstrip().startswith("#")]
    if not classes:
        raise ValueError("The test class list names no classes.")
    if len(set(classes)) != len(classes):
        raise ValueError("The test class list names a class more than once.")
    return frozenset(classes)


def select_classes(
    test_cases: dict[str, list[str]], classes: frozenset[str]
) -> dict[str, list[str]]:
    """Keeps the tests of the listed classes, including their nested classes.

    A listed class without discovered tests is an error, so the list cannot
    silently go stale when a class is renamed or removed.
    """
    selected: dict[str, list[str]] = {}
    matched: set[str] = set()
    for method_name, cases in test_cases.items():
        declaring_class = method_name.rsplit(".", 1)[0].split("+", 1)[0]
        if declaring_class in classes:
            selected[method_name] = cases
            matched.add(declaring_class)
    missing = sorted(classes - matched)
    if missing:
        raise ValueError(
            "The test class list names classes with no discovered tests: "
            + ", ".join(missing[:5])
            + (f" and {len(missing) - 5} more" if len(missing) > 5 else "")
        )
    return selected


def load_timing_weights(
    path: Path,
    method_counts: Counter[str],
) -> tuple[dict[str, float], int]:
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        raise ValueError(f"Cannot read compiler-test timing history: {error}") from error
    if not isinstance(value, dict) or value.get("schemaVersion") != 3:
        raise ValueError("Compiler-test timing history has an unsupported schema.")
    methods = value.get("methods")
    if not isinstance(methods, dict):
        raise ValueError("Compiler-test timing history has no method map.")

    known: dict[str, tuple[float, int]] = {}
    for method_name, timing in methods.items():
        if method_name not in method_counts:
            continue
        if not isinstance(timing, dict):
            raise ValueError(f"Invalid timing history for {method_name}.")
        duration = timing.get("durationSeconds")
        cases = timing.get("cases")
        if (
            not isinstance(duration, (int, float))
            or isinstance(duration, bool)
            or duration < 0
            or not math.isfinite(duration)
            or not isinstance(cases, int)
            or isinstance(cases, bool)
            or cases <= 0
        ):
            raise ValueError(f"Invalid timing history for {method_name}.")
        if duration > 0:
            known[method_name] = (float(duration), cases)

    # A selection of classes new to the repository has no history yet
    # (docs/review-standards.md): every case then weighs the same.
    seconds_per_case = (
        sum(item[0] for item in known.values()) / sum(item[1] for item in known.values())
        if known
        else 1.0
    )
    weights = {
        method_name: known[method_name][0]
        if method_name in known
        else count * seconds_per_case
        for method_name, count in method_counts.items()
    }
    return weights, len(method_counts) - len(known)


def listed_name(display_name: str) -> str:
    return display_name if len(display_name) <= LISTED_LENGTH else display_name[:LISTED_LENGTH - len(SHORTENED)] + SHORTENED


def load_case_timing_weights(path: Path) -> dict[str, float]:
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        raise ValueError(f"Cannot read compiler-test timing history: {error}") from error
    if not isinstance(value, dict) or value.get("schemaVersion") != 3:
        raise ValueError("Compiler-test timing history has an unsupported schema.")
    cases = value.get("cases")
    if not isinstance(cases, dict):
        raise ValueError("Compiler-test timing history has no case map.")

    weights: dict[str, float] = {}
    for display_name, duration in cases.items():
        if not isinstance(display_name, str):
            raise ValueError("Invalid compiler-test case timing history.")
        if (
            not isinstance(duration, (int, float))
            or isinstance(duration, bool)
            or duration < 0
            or not math.isfinite(duration)
        ):
            raise ValueError(f"Invalid timing history for {display_name}.")
        if duration > 0:
            weights[listed_name(display_name)] = float(duration)
    return weights


def case_arguments(method_name: str, display_name: str) -> str | None:
    """A case's arguments in their parentheses."""
    if not display_name.startswith(f"{method_name}(") or not display_name.endswith((")", SHORTENED)):
        return None
    arguments = display_name[len(method_name):]
    return None if arguments == "()" else arguments


def escape_for_vstest(text: str) -> str:
    return "".join(f"\\{character}" if character in FILTER_SPECIAL_CHARACTERS else character for character in text)


def are_selectable(arguments: list[str | None]) -> bool:
    """Whether a DisplayName filter can select each case alone. VSTest keeps every name that contains the filter's
    text, without regard to case, so no case may contain another one's arguments."""
    if any(value is None for value in arguments):
        return False
    folded = [value.casefold() for value in arguments]
    if len(set(folded)) != len(folded):
        return False
    return not any(value in container[1:] for container in folded if "(" in container[1:] for value in folded)


def create_execution_items(
    test_cases: dict[str, list[str]],
    method_weights: dict[str, float],
    case_weights: dict[str, float] | None = None,
    split_threshold_seconds: float = DEFAULT_SPLIT_THRESHOLD_SECONDS,
) -> list[ShardItem]:
    if split_threshold_seconds <= 0 or not math.isfinite(split_threshold_seconds):
        raise ValueError("Split threshold must be a positive finite duration.")
    if set(method_weights) != set(test_cases):
        raise ValueError("Method weights must cover every discovered test method exactly once.")

    known_cases = case_weights or {}
    items: list[ShardItem] = []
    for method_name in sorted(test_cases):
        display_names = test_cases[method_name]
        method_weight = method_weights[method_name]
        # A theory the history leaves out may take far longer than the average
        # its weight assumes, so its cases are placed one by one.
        unrecorded = case_weights is not None and not any(
            name in known_cases for name in display_names
        )
        can_split = (
            len(display_names) > 1
            and (method_weight > split_threshold_seconds or unrecorded)
            and are_selectable([case_arguments(method_name, name) for name in display_names])
        )
        if not can_split:
            items.append(ShardItem(method_name, None, len(display_names), method_weight))
            continue

        fallback_weight = method_weight / len(display_names)
        for display_name in display_names:
            items.append(ShardItem(
                method_name,
                display_name,
                1,
                known_cases.get(display_name, fallback_weight),
            ))
    return items


def create_execution_shards(
    items: list[ShardItem],
    shard_count: int,
    parallel_lanes: int = DEFAULT_PARALLEL_LANES,
) -> list[list[ShardItem]]:
    if shard_count < 1:
        raise ValueError("Shard count must be at least one.")
    if parallel_lanes < 1:
        raise ValueError("Parallel lanes must be at least one.")
    if not items:
        raise ValueError("The execution plan contains no tests.")
    if any(item.weight <= 0 or not math.isfinite(item.weight) for item in items):
        raise ValueError("Shard weights must be positive finite durations.")

    # A shard lasts as long as its load spread over the lanes, or as its
    # longest class, whose tests run in turn, whichever is longer. Each item
    # goes where the shard it joins finishes soonest.
    shards: list[list[ShardItem]] = [[] for _ in range(shard_count)]
    loads = [0.0] * shard_count
    class_loads: list[dict[str, float]] = [{} for _ in range(shard_count)]
    longest_classes = [0.0] * shard_count
    for item in sorted(
        items,
        key=lambda value: (-value.weight, value.method_name, value.display_name or ""),
    ):
        test_class = item.method_name.rsplit(".", 1)[0]

        def finish(candidate: int) -> float:
            return max(
                (loads[candidate] + item.weight) / parallel_lanes,
                longest_classes[candidate],
                class_loads[candidate].get(test_class, 0.0) + item.weight,
            )

        shard_index = min(
            range(shard_count),
            key=lambda candidate: (finish(candidate), loads[candidate], candidate),
        )
        shards[shard_index].append(item)
        loads[shard_index] += item.weight
        class_load = class_loads[shard_index].get(test_class, 0.0) + item.weight
        class_loads[shard_index][test_class] = class_load
        longest_classes[shard_index] = max(longest_classes[shard_index], class_load)
    return shards


# Performance tests assert how long work takes, which depends on the load on
# the host, so shards leave them to an explicit Category=Performance run.
NORMAL_RUN_EXCLUSION = "Category!=Performance"


def create_vstest_filter(
    items: list[str | ShardItem], escape: Callable[[str], str] | None = None
) -> str:
    if not items:
        raise ValueError("The selected shard contains no test methods.")

    clauses: list[str] = []
    for value in items:
        item = value if isinstance(value, ShardItem) else ShardItem(value, None, 1, 1.0)
        if item.display_name is None:
            clauses.append(f"FullyQualifiedName={item.method_name}")
            continue
        arguments = case_arguments(item.method_name, item.display_name)
        if arguments is None:
            raise ValueError(f"Cannot select discovered test case exactly: {item.display_name}")
        # DisplayName~ matches a substring, so the arguments go with their parentheses: "chunk: 1" alone also matches the
        # case "chunk: 10".
        encode = escape or filter_value
        clauses.append(
            f"(FullyQualifiedName={item.method_name}"
            f"&DisplayName~{encode(escape_for_vstest(arguments))})"
        )
    return f"({'|'.join(sorted(clauses))})&{NORMAL_RUN_EXCLUSION}"


def filter_value(text: str) -> str:
    """Escapes a display-name fragment for a VSTest filter.

    VSTest decodes each %XX escape as one character, so a percent-encoded UTF-8
    sequence never matches. Only ASCII is escaped; other characters, such as
    the '···' xUnit writes after a shortened argument, stay as they are.
    """
    return "".join(
        character if ord(character) > 0x7F else quote(character, safe=".-_")
        for character in text
    )


def write_run_settings(path: Path, items: list[str | ShardItem]) -> None:
    """Writes the shard's filter as run settings: it can pass Linux's 128 KiB limit on one
    command-line argument, which a file does not have. VSTest reads it as written, so case
    arguments only have VSTest's own escapes; the percent-encoding filter_value adds is for
    MSBuild, which decodes the command line's filter."""
    settings = ElementTree.Element("RunSettings")
    configuration = ElementTree.SubElement(settings, "RunConfiguration")
    ElementTree.SubElement(configuration, "TestCaseFilter").text = create_vstest_filter(
        items, lambda arguments: arguments)
    ElementTree.ElementTree(settings).write(path, encoding="utf-8", xml_declaration=True)


def write_plan(path: Path, items: list[ShardItem]) -> None:
    """Records what the shard selects, for check-compiler-test-shard.py."""
    path.write_text(
        json.dumps(
            {
                "items": [
                    {"method": item.method_name, "displayName": item.display_name}
                    for item in items
                ]
            },
            indent=1,
        )
        + "\n",
        encoding="utf-8",
    )


def main() -> int:
    parser = argparse.ArgumentParser(
        description=(
            "Create a deterministic VSTest filter for one test shard."
        )
    )
    parser.add_argument("test_listing", type=Path)
    parser.add_argument("--shard-count", type=int, required=True)
    parser.add_argument("--shard-index", type=int, required=True)
    parser.add_argument("--timings", type=Path)
    # Pull request CI runs a listed tier of classes; the release runs every test.
    parser.add_argument("--classes", type=Path)
    # Other test projects shard the same way by their own namespace.
    parser.add_argument("--namespace", default=TEST_NAMESPACE)
    # The shard's selection, which the run's results are checked against.
    parser.add_argument("--plan-output", type=Path)
    # Run settings that carry the filter, printed otherwise.
    parser.add_argument("--settings-output", type=Path)
    parser.add_argument(
        "--split-threshold-seconds",
        type=float,
        default=DEFAULT_SPLIT_THRESHOLD_SECONDS,
    )
    args = parser.parse_args()

    if args.shard_index < 0 or args.shard_index >= args.shard_count:
        parser.error("--shard-index must be within the configured shard count")

    try:
        test_cases = parse_test_cases(
            args.test_listing.read_text(encoding="utf-8").splitlines(), args.namespace
        )
        if args.classes is not None:
            test_cases = select_classes(test_cases, load_class_list(args.classes))
        method_counts = Counter({name: len(cases) for name, cases in test_cases.items()})
        weights = None
        case_weights: dict[str, float] | None = None
        fallback_methods = len(method_counts)
        if args.timings is not None:
            weights, fallback_methods = load_timing_weights(args.timings, method_counts)
            case_weights = load_case_timing_weights(args.timings)
        method_weights = weights or {
            name: float(count) for name, count in method_counts.items()
        }
        items = create_execution_items(
            test_cases,
            method_weights,
            case_weights,
            args.split_threshold_seconds,
        )
        shards = create_execution_shards(items, args.shard_count)
        selected_items = shards[args.shard_index]
        selected_cases = sum(item.cases for item in selected_items)
        selected_weight = sum(item.weight for item in selected_items)
        if args.settings_output is not None:
            write_run_settings(args.settings_output, selected_items)
        else:
            print(create_vstest_filter(selected_items))
        if args.plan_output is not None:
            write_plan(args.plan_output, selected_items)
        print(
            (
                f"compiler-test shard {args.shard_index + 1}/{args.shard_count}: "
                f"{len(selected_items)} scheduling units, {selected_cases} discovered cases, "
                f"projected weight {selected_weight:.3f}; "
                f"{fallback_methods} methods use discovered-case fallback"
            ),
            file=sys.stderr,
        )
    except (OSError, UnicodeError, ValueError) as error:
        parser.error(str(error))

    return 0


if __name__ == "__main__":
    raise SystemExit(main())

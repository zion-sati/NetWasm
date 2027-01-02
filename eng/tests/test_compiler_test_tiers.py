# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import re
import subprocess
import unittest
from pathlib import Path


REPOSITORY_ROOT = Path(__file__).parents[2]
PROJECT = "tests/NetWasm.Compiler.Tests"
NAMESPACE = "NetWasm.Compiler.Tests."
PULL_REQUEST = "eng/compiler-test-pr-tier.txt"
RELEASE_ONLY = "eng/compiler-test-release-only.txt"

CLASS = re.compile(r"^(?:(?:public|internal|sealed|abstract|partial|file) )*class (\w+)", re.MULTILINE)
# A member of the class or of one nested in it; deeper, it is source text that a test writes.
TEST = re.compile(r"^ {4}(?: {4})?\[(?:\w+, )*\w*(?:Fact|Theory)\b", re.MULTILINE)


def test_classes(source: str) -> set[str]:
    """The top level classes of a file that have tests, a nested class's tests counting for the class around it."""
    namespace = re.search(r"^namespace ([\w.]+)", source, re.MULTILINE)
    declared = list(CLASS.finditer(source))
    ends = [declaration.start() for declaration in declared[1:]] + [len(source)]
    return {f"{namespace[1]}.{declaration[1]}" for declaration, end in zip(declared, ends)
            if namespace and TEST.search(source, declaration.end(), end)}


def listed(path: str) -> list[str]:
    lines = (REPOSITORY_ROOT / path).read_text(encoding="utf-8").splitlines()
    return [line.strip() for line in lines if line.strip() and not line.startswith("#")]


class CompilerTestTiersTests(unittest.TestCase):
    def test_a_file_names_its_classes_with_tests(self) -> None:
        self.assertEqual({"A.B.First", "A.B.Third"}, test_classes(
            "namespace A.B;\n"
            "public sealed class First\n{\n    [Fact]\n    public void One() { }\n}\n"
            "internal static class Second\n{\n}\n"
            "public sealed partial class Third\n{\n    private sealed class Inner { }\n    [Theory]\n    public void Two(int i) { }\n}\n"
            "file sealed class Fourth\n{\n    string text = \"\"\"\n            [Fact]\n        \"\"\";\n}\n"))

    # A class that is in neither list runs only in a release, and nobody decided that.
    def test_every_compiler_test_class_is_in_one_tier(self) -> None:
        files = subprocess.run(["git", "-C", str(REPOSITORY_ROOT), "ls-files", f"{PROJECT}/*.cs"],
                               capture_output=True, text=True, check=True).stdout.splitlines()
        classes = set().union(*(test_classes((REPOSITORY_ROOT / file).read_text(encoding="utf-8")) for file in files))
        pull_request, release_only = listed(PULL_REQUEST), listed(RELEASE_ONLY)
        self.assertTrue(classes)
        self.assertEqual([], sorted(name for name in classes if not name.startswith(NAMESPACE)),
                         f"CI runs the classes in {NAMESPACE[:-1]} and its namespaces only")
        self.assertEqual([], sorted(classes.difference(pull_request, release_only)),
                         f"add each to {PULL_REQUEST}, or to {RELEASE_ONLY} if it takes over 10 seconds")
        self.assertEqual([], sorted(set(pull_request).intersection(release_only)), "in both lists")
        self.assertEqual([], sorted(set(release_only).difference(classes)), f"in {RELEASE_ONLY} without tests")


if __name__ == "__main__":
    unittest.main()

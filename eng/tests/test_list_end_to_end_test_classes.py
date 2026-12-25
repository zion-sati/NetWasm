# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
from pathlib import Path
import sys
import unittest


SCRIPT_PATH = Path(__file__).resolve().parents[1] / "list-end-to-end-test-classes.py"
SPEC = importlib.util.spec_from_file_location("list_end_to_end_test_classes", SCRIPT_PATH)
assert SPEC is not None and SPEC.loader is not None
LIST = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = LIST
SPEC.loader.exec_module(LIST)

LISTING = [
    "The following Tests are available:",
    "    NetWasm.Compiler.Tests.LoopCompilationTests.Runs(level: O3, text: \"a.b(c)\")",
    "    NetWasm.Compiler.Tests.LoopCompilationTests+Nested.Runs",
    "    NetWasm.Compiler.Tests.Correctness.CasesCorpusTests.Agrees",
    "    NetWasm.Compiler.Tests.LoopPlannerTests.Plans",
    "    Another.Tests.OtherCompilationTests.Runs",
]


class ListEndToEndTestClassesTests(unittest.TestCase):
    def test_names_the_compilation_tests_and_the_corpus_classes_once_each(self):
        classes = LIST.end_to_end_classes(
            LISTING,
            ["# a comment", "", "NetWasm.Compiler.Tests.Correctness.CasesCorpusTests",
             "NetWasm.Compiler.Tests.Correctness.RemovedCorpusTests"])

        self.assertEqual(
            ["NetWasm.Compiler.Tests.Correctness.CasesCorpusTests", "NetWasm.Compiler.Tests.LoopCompilationTests"],
            classes)

    def test_a_listing_without_any_is_an_error(self):
        with self.assertRaisesRegex(ValueError, "names no end-to-end"):
            LIST.end_to_end_classes(["    NetWasm.Compiler.Tests.LoopPlannerTests.Plans"], [])

    def test_a_missing_argument_is_a_usage_error(self):
        self.assertEqual(2, LIST.main(["listing"]))


if __name__ == "__main__":
    unittest.main()

# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
import json
from pathlib import Path
import sys
import tempfile
import unittest


SCRIPT_PATH = Path(__file__).resolve().parents[1] / "merge-coverlet-reports.py"
SPEC = importlib.util.spec_from_file_location("coverlet_reports", SCRIPT_PATH)
assert SPEC is not None and SPEC.loader is not None
REPORTS = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = REPORTS
SPEC.loader.exec_module(REPORTS)


def report(line_hits: int, branch_hits: int, ordinal: int = 0) -> dict:
    return {"Compiler.dll": {"Compiler.cs": {"Compiler": {"Run": {
        "Lines": {"10": line_hits},
        "Branches": [{"Line": 10, "Offset": 4, "EndOffset": 8, "Path": 0,
                      "Ordinal": ordinal, "Hits": branch_hits}],
    }}}}}


class MergeCoverletReportsTests(unittest.TestCase):
    def merge(self, *reports: dict) -> dict:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            paths = []
            for index, value in enumerate(reports):
                path = root / f"{index}.json"
                path.write_text(json.dumps(value), encoding="utf-8")
                paths.append(path)
            output = root / "merged" / "coverage.json"
            REPORTS.merge_coverlet_reports(paths, output)
            return json.loads(output.read_text(encoding="utf-8"))

    def test_sums_line_hits_and_the_hits_of_the_same_branch(self):
        merged = self.merge(report(2, 1), report(3, 0))
        method = merged["Compiler.dll"]["Compiler.cs"]["Compiler"]["Run"]
        self.assertEqual({"10": 5}, method["Lines"])
        self.assertEqual(1, len(method["Branches"]))
        self.assertEqual(1, method["Branches"][0]["Hits"])

    def test_reports_of_two_systems_name_a_file_by_its_path_from_the_root(self):
        def of(name: str, hits: int) -> dict:
            files = {name: value for value in report(hits, 0)["Compiler.dll"].values()}
            return {"Compiler.dll": files}

        for root, file in (("/work/N/N", "/work/N/N/src/A/B.cs"), ("D:\\a\\N\\N\\", "D:\\a\\N\\N\\src\\A\\B.cs")):
            with self.subTest(root=root):
                self.assertEqual({"src/A/B.cs"}, REPORTS.below(of(file, 1), root)["Compiler.dll"].keys())
        # What is in another folder keeps its name, and so does what has its path from the root already.
        for name in ("src/A/B.cs", "/_/src/A/obj/C.g.cs", "/work/N/NN/src/A/B.cs"):
            self.assertEqual({name}, REPORTS.below(of(name, 1), "/work/N/N")["Compiler.dll"].keys())

    def test_the_merge_adds_a_report_of_another_system(self):
        with tempfile.TemporaryDirectory() as directory:
            here, there, output = (Path(directory) / name for name in ("here.json", "there.json", "merged.json"))
            here.write_text(json.dumps({"A.dll": {"/work/src/A.cs": report(0, 0)["Compiler.dll"]["Compiler.cs"]}}), encoding="utf-8")
            there.write_text(json.dumps({"A.dll": {"src/A.cs": report(2, 1)["Compiler.dll"]["Compiler.cs"]}}), encoding="utf-8")
            self.assertEqual(0, REPORTS.main(["--source-root", "/work", "--output", str(output), str(here), str(there)]))
            merged = json.loads(output.read_text(encoding="utf-8"))["A.dll"]
        self.assertEqual({"src/A.cs"}, merged.keys())
        self.assertEqual({"10": 2}, merged["src/A.cs"]["Compiler"]["Run"]["Lines"])

    # A line or branch run more than 2^31 times in one report wraps Coverlet's
    # 32-bit counter negative; it was still run.
    def test_reads_a_wrapped_hit_count_as_run(self):
        merged = self.merge(report(-2066561544, -1), report(3, 0))
        method = merged["Compiler.dll"]["Compiler.cs"]["Compiler"]["Run"]
        self.assertEqual({"10": 2**32 - 2066561544 + 3}, method["Lines"])
        self.assertEqual(2**32 - 1, method["Branches"][0]["Hits"])

    # A merged report's counts can pass 2^32; merging it again keeps them.
    def test_merges_a_merged_report_whose_counts_pass_two_to_the_32(self):
        merged = self.merge(report(9_295_955_476, 2**32 + 7), report(3, 0))
        method = merged["Compiler.dll"]["Compiler.cs"]["Compiler"]["Run"]
        self.assertEqual({"10": 9_295_955_479}, method["Lines"])
        self.assertEqual(2**32 + 7, method["Branches"][0]["Hits"])

    def test_keeps_distinct_branches_and_methods_apart(self):
        other = report(1, 4, ordinal=1)
        other["Compiler.dll"]["Compiler.cs"]["Compiler"]["Stop"] = {"Lines": {"20": 0}, "Branches": []}
        merged = self.merge(report(0, 0), other)
        methods = merged["Compiler.dll"]["Compiler.cs"]["Compiler"]
        self.assertEqual([0, 4], sorted(branch["Hits"] for branch in methods["Run"]["Branches"]))
        self.assertEqual({"20": 0}, methods["Stop"]["Lines"])

    def test_rejects_malformed_reports(self):
        cases = [
            ([], "not a JSON object"),
            ({"Compiler.dll": []}, "Invalid file map"),
            ({"Compiler.dll": {"Compiler.cs": []}}, "Invalid class map"),
            ({"Compiler.dll": {"Compiler.cs": {"Compiler": []}}}, "Invalid method map"),
            ({"Compiler.dll": {"Compiler.cs": {"Compiler": {"Run": []}}}}, "Invalid coverage"),
            ({"Compiler.dll": {"Compiler.cs": {"Compiler": {"Run": {"Lines": [], "Branches": []}}}}},
             "Invalid Coverlet method shape"),
            ({"Compiler.dll": {"Compiler.cs": {"Compiler": {"Run": {"Lines": {"1": -(2**31) - 1}, "Branches": []}}}}},
             "Invalid line hit count"),
            ({"Compiler.dll": {"Compiler.cs": {"Compiler": {"Run": {"Lines": {"1": "1"}, "Branches": []}}}}},
             "Invalid line hit count"),
            ({"Compiler.dll": {"Compiler.cs": {"Compiler": {"Run": {"Lines": {}, "Branches": [{"Line": 1}]}}}}},
             "Incomplete branch coverage"),
            ({"Compiler.dll": {"Compiler.cs": {"Compiler": {"Run": {"Lines": {}, "Branches": [
                {"Line": 1, "Offset": 0, "EndOffset": 1, "Path": 0, "Ordinal": 0, "Hits": True}]}}}}},
             "Invalid branch hit count"),
        ]
        for value, message in cases:
            with self.subTest(message=message), self.assertRaisesRegex(ValueError, message):
                self.merge(value)

    def test_rejects_an_unreadable_report(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "broken.json"
            path.write_text("{", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "Cannot read Coverlet report"):
                REPORTS.merge_coverlet_reports([path], Path(directory) / "out.json")

    def test_command_line_merges_into_the_output(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            first, second, output = root / "a.json", root / "b.json", root / "merged.json"
            first.write_text(json.dumps(report(1, 1)), encoding="utf-8")
            second.write_text(json.dumps(report(1, 1)), encoding="utf-8")
            self.assertEqual(0, REPORTS.main(["--output", str(output), str(first), str(second)]))
            merged = json.loads(output.read_text(encoding="utf-8"))
            self.assertEqual(2, merged["Compiler.dll"]["Compiler.cs"]["Compiler"]["Run"]["Lines"]["10"])
            first.write_text("[]", encoding="utf-8")
            with self.assertRaises(SystemExit):
                REPORTS.main(["--output", str(output), str(first)])


if __name__ == "__main__":
    unittest.main()

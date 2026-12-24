# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
import io
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch


REPOSITORY = Path(__file__).resolve().parents[2]
SCRIPT = REPOSITORY / "eng" / "run-compiler-tests-sharded.py"
SPEC = importlib.util.spec_from_file_location("compiler_test_runner", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
RUNNER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(RUNNER)


class CompilerTestRunnerCoverageTests(unittest.TestCase):
    @staticmethod
    def report(hits):
        return {"Compiler.dll": {"File.cs": {"Class": {
            "Method": {"Lines": {"1": hits}, "Branches": []},
        }}}}

    def execute(self, root, *, failed=False, missing=False, coverage=True):
        output = root / "coverage.json"
        output.write_text(json.dumps(self.report(3)), encoding="utf-8")
        outcomes = []
        for index in range(2):
            report = root / f"shard-{index}.json"
            if not (missing and index == 1):
                report.write_text(json.dumps(self.report(index + 1)), encoding="utf-8")
            log = root / f"shard-{index}.log"
            log.write_text("test outcome\n", encoding="utf-8")
            outcomes.append({
                "index": index,
                "seconds": 0.1,
                "exitCode": 1 if failed and index == 1 else 0,
                "coverage": str(report),
                "log": str(log),
            })
        arguments = [
            str(SCRIPT), "--source", str(REPOSITORY),
            "--results-directory", str(root / "results"), "--shard-count", "2",
        ]
        if coverage:
            arguments.extend(["--coverage-output", str(output)])
        listing = subprocess.CompletedProcess([], 0,
            "The following Tests are available:\n"
            "    NetWasm.Compiler.Tests.FirstTests.Run\n"
            "    NetWasm.Compiler.Tests.SecondTests.Run\n", "")
        shard_module = RUNNER.load_shard_module(REPOSITORY)
        weights = {
            "NetWasm.Compiler.Tests.FirstTests.Run": 1.0,
            "NetWasm.Compiler.Tests.SecondTests.Run": 1.0,
        }
        with (
            patch.object(sys, "argv", arguments),
            patch.object(RUNNER.subprocess, "run", return_value=listing),
            patch.object(RUNNER, "find_test_output", return_value=root),
            patch.object(RUNNER, "load_shard_module", return_value=shard_module),
            patch.object(shard_module, "load_timing_weights", return_value=(weights, 2)),
            patch.object(RUNNER, "run_shard", side_effect=lambda **kwargs: outcomes[kwargs["index"]]),
            patch.object(sys, "stdout", io.StringIO()),
            patch.object(sys, "stderr", io.StringIO()),
        ):
            result = RUNNER.main()
        return result, json.loads(output.read_text(encoding="utf-8"))

    def test_failed_shard_still_merges_all_coverage_and_retains_failure(self):
        with tempfile.TemporaryDirectory() as temporary:
            result, report = self.execute(Path(temporary), failed=True)
        self.assertEqual(1, result)
        self.assertEqual(self.report(6), report)

    def test_successful_shards_merge_existing_and_new_coverage(self):
        with tempfile.TemporaryDirectory() as temporary:
            result, report = self.execute(Path(temporary))
        self.assertEqual(0, result)
        self.assertEqual(self.report(6), report)

    def test_missing_report_fails_without_publishing_partial_coverage(self):
        for failed in (False, True):
            with self.subTest(failed=failed), tempfile.TemporaryDirectory() as temporary:
                result, report = self.execute(Path(temporary), failed=failed, missing=True)
            self.assertEqual(1, result)
            self.assertEqual(self.report(3), report)

    def test_failure_without_coverage_keeps_the_failure_verdict(self):
        with tempfile.TemporaryDirectory() as temporary:
            result, report = self.execute(Path(temporary), failed=True, coverage=False)
        self.assertEqual(1, result)
        self.assertEqual(self.report(3), report)


class CompilerTestRunnerShardPlanTests(unittest.TestCase):
    TRX_NAMESPACE = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"
    WHOLE = "NetWasm.Compiler.Tests.FirstTests.Run"
    CASE = "NetWasm.Compiler.Tests.SecondTests.Run(value: 1)"

    def run_shard(self, root, ran, report=None):
        shard_module = RUNNER.load_shard_module(REPOSITORY)
        items = [
            shard_module.ShardItem(self.WHOLE, None, 2, 1.0),
            shard_module.ShardItem("NetWasm.Compiler.Tests.SecondTests.Run", self.CASE, 1, 1.0),
        ]

        def test_run(command, **_):
            if ran is not None:
                results = Path(command[command.index("--results-directory") + 1])
                names = "".join(f'<UnitTestResult testName="{name}" outcome="Passed" />' for name in ran)
                (results / "compiler-01.trx").write_text(
                    f'<TestRun xmlns="{self.TRX_NAMESPACE}"><Results>{names}</Results></TestRun>', encoding="utf-8")
                if report is not None:
                    (results / "coverage").mkdir()
                    (results / "coverage" / "coverage.json").write_text(json.dumps(report), encoding="utf-8")
            return subprocess.CompletedProcess(command, 0)

        with patch.object(RUNNER.subprocess, "run", side_effect=test_run):
            outcome = RUNNER.run_shard(
                index=0, total=1, items=items, source=REPOSITORY, results=root, dotnet="dotnet",
                configuration="Release", shard_module=shard_module, coverage=report is not None,
                shared_test_output=None if report is None else self.built_output(root),
                dependency_root=root)
        return outcome, Path(outcome["log"]).read_text(encoding="utf-8")

    @staticmethod
    def built_output(root):
        output = root / "built"
        output.mkdir()
        return output

    def test_a_report_with_a_module_is_kept(self):
        with tempfile.TemporaryDirectory() as temporary:
            outcome, _ = self.run_shard(Path(temporary), [self.WHOLE, self.CASE], report={"Compiler.dll": {}})
        self.assertEqual(0, outcome["exitCode"])
        self.assertIn("coverage", outcome)

    def test_a_report_without_a_module_fails_the_shard(self):
        with tempfile.TemporaryDirectory() as temporary:
            outcome, log = self.run_shard(Path(temporary), [self.WHOLE, self.CASE], report={})
        self.assertEqual(1, outcome["exitCode"])
        self.assertNotIn("coverage", outcome)
        self.assertIn("with a module, found 0 and 1 without one", log)

    def test_a_shard_that_ran_its_whole_plan_passes(self):
        with tempfile.TemporaryDirectory() as temporary:
            outcome, _ = self.run_shard(Path(temporary), [f"{self.WHOLE}(value: 2)", self.CASE])
        self.assertEqual(0, outcome["exitCode"])

    def test_a_planned_case_without_a_result_fails_the_shard(self):
        with tempfile.TemporaryDirectory() as temporary:
            outcome, log = self.run_shard(Path(temporary), [self.WHOLE])
        self.assertEqual(1, outcome["exitCode"])
        self.assertIn("The shard did not run 1 of the tests its filter selects", log)
        self.assertIn(self.CASE, log)

    def test_a_planned_method_without_a_result_fails_the_shard(self):
        with tempfile.TemporaryDirectory() as temporary:
            outcome, log = self.run_shard(Path(temporary), [self.CASE])
        self.assertEqual(1, outcome["exitCode"])
        self.assertIn(f"  {self.WHOLE}\n", log)

    def test_a_shard_without_results_fails(self):
        with tempfile.TemporaryDirectory() as temporary:
            outcome, log = self.run_shard(Path(temporary), None)
        self.assertEqual(1, outcome["exitCode"])
        self.assertIn("Cannot read test results", log)


class CompilerTestRunnerListingTests(unittest.TestCase):
    """The plan's listing applies the exclusion every shard's filter ends in, so the plan lists no test a shard cannot
    select: a Performance test in the plan made a passing shard fail for not running it."""

    def test_listing_without_a_requested_filter_excludes_the_normal_runs_exclusion(self):
        self.assertEqual("Category!=Performance", RUNNER.listing_filter(None, "Category!=Performance"))

    def test_listing_with_a_requested_filter_applies_both(self):
        self.assertEqual(
            "(FullyQualifiedName~Foo|Name=Bar)&Category!=Performance",
            RUNNER.listing_filter("FullyQualifiedName~Foo|Name=Bar", "Category!=Performance"),
        )

    def test_the_listing_excludes_what_every_shard_filter_excludes(self):
        shards = RUNNER.load_shard_module(REPOSITORY)
        shard_filter = shards.create_vstest_filter(["NetWasm.Compiler.Tests.FirstTests.Run"])
        self.assertTrue(shard_filter.endswith(f"&{shards.NORMAL_RUN_EXCLUSION}"))
        self.assertEqual(shards.NORMAL_RUN_EXCLUSION, RUNNER.listing_filter(None, shards.NORMAL_RUN_EXCLUSION))


if __name__ == "__main__":
    unittest.main()

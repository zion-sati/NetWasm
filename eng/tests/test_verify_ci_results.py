# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
from pathlib import Path
import sys
import unittest


SCRIPT = Path(__file__).resolve().parents[1] / "verify-ci-results.py"
SPEC = importlib.util.spec_from_file_location("verify_ci_results", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
RESULTS = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = RESULTS
SPEC.loader.exec_module(RESULTS)


class CiResultTests(unittest.TestCase):
    def test_documentation_scope_accepts_only_documentation_gate(self):
        RESULTS.verify("docs", {
            "impact": "success",
            "docs": "success",
            "ci-infrastructure": "skipped",
            "test": "skipped",
            "compiler": "skipped",
            "javascript-contracts": "skipped",
            "timings": "skipped",
            "package": "skipped",
            "host-tools": "skipped",
            "verify-packages": "skipped",
            "runtime-pack-hosts": "skipped",
            "loaded-compiler": "skipped",
            "browser-hosts": "skipped",
            "doomsharp": "skipped",
            "open-source-suts": "skipped",
            "library-suites": "skipped",
        })

    def test_ci_scope_accepts_only_ci_infrastructure_gate(self):
        RESULTS.verify("ci", {
            "impact": "success",
            "docs": "skipped",
            "ci-infrastructure": "success",
            "test": "skipped",
            "compiler": "skipped",
            "javascript-contracts": "skipped",
            "timings": "skipped",
            "package": "skipped",
            "host-tools": "skipped",
            "verify-packages": "skipped",
            "runtime-pack-hosts": "skipped",
            "loaded-compiler": "skipped",
            "browser-hosts": "skipped",
            "doomsharp": "skipped",
            "open-source-suts": "skipped",
            "library-suites": "skipped",
        })

    def test_full_scope_accepts_every_heavy_gate(self):
        RESULTS.verify("full", {
            "impact": "success",
            "docs": "skipped",
            "ci-infrastructure": "skipped",
            "test": "success",
            "compiler": "success",
            "javascript-contracts": "success",
            "timings": "success",
            "package": "success",
            "host-tools": "success",
            "verify-packages": "success",
            "runtime-pack-hosts": "success",
            "loaded-compiler": "success",
            "browser-hosts": "success",
            "doomsharp": "success",
            "open-source-suts": "success",
            "library-suites": "success",
        })

    def test_reuse_scope_accepts_only_the_qualification_gate(self):
        RESULTS.verify("reuse", {
            "impact": "success",
            "docs": "skipped",
            "ci-infrastructure": "skipped",
            "test": "skipped",
            "compiler": "skipped",
            "javascript-contracts": "skipped",
            "timings": "skipped",
            "package": "skipped",
            "host-tools": "skipped",
            "verify-packages": "skipped",
            "runtime-pack-hosts": "skipped",
            "loaded-compiler": "skipped",
            "browser-hosts": "skipped",
            "doomsharp": "skipped",
            "open-source-suts": "skipped",
            "library-suites": "skipped",
        })

    def test_failed_impact_unknown_scope_and_missing_gate_fail(self):
        with self.assertRaisesRegex(ValueError, "impact classification failed"):
            RESULTS.verify("full", {"impact": "failure"})
        with self.assertRaisesRegex(ValueError, "unsupported CI impact scope"):
            RESULTS.verify("unknown", {"impact": "success"})
        with self.assertRaisesRegex(ValueError, "runtime-pack-hosts"):
            RESULTS.verify("full", {
                "impact": "success",
                "docs": "skipped",
                "ci-infrastructure": "skipped",
                "test": "success",
                "compiler": "success",
                "javascript-contracts": "success",
                "timings": "success",
                "package": "success",
                "host-tools": "success",
                "verify-packages": "success",
                "runtime-pack-hosts": "failure",
                "loaded-compiler": "success",
                "browser-hosts": "skipped",
                "doomsharp": "skipped",
                "open-source-suts": "skipped",
                "library-suites": "skipped",
            })

    def test_failed_compiler_shards_fail_a_full_run(self):
        with self.assertRaisesRegex(ValueError, "compiler"):
            RESULTS.verify("full", {
                "impact": "success",
                "docs": "skipped",
                "ci-infrastructure": "skipped",
                "test": "success",
                "compiler": "failure",
                "javascript-contracts": "success",
                "timings": "success",
                "package": "success",
                "host-tools": "success",
                "verify-packages": "success",
                "runtime-pack-hosts": "success",
                "loaded-compiler": "success",
                "browser-hosts": "success",
                "doomsharp": "success",
                "open-source-suts": "success",
                "library-suites": "success",
            })

    def test_a_loaded_compiler_job_that_did_not_pass_fails_a_full_run(self):
        passed = {gate: "success" for gate in RESULTS.GATES} | {"docs": "skipped", "ci-infrastructure": "skipped"}
        RESULTS.verify("full", passed)
        for result in ("failure", "skipped", "cancelled", ""):
            with self.subTest(result=result), self.assertRaisesRegex(ValueError, "loaded-compiler"):
                RESULTS.verify("full", passed | {"loaded-compiler": result})

    def test_failed_open_source_systems_fail_a_full_run(self):
        with self.assertRaisesRegex(ValueError, "open-source-suts"):
            RESULTS.verify("full", {
                "impact": "success",
                "docs": "skipped",
                "ci-infrastructure": "skipped",
                "test": "success",
                "compiler": "success",
                "javascript-contracts": "success",
                "timings": "success",
                "package": "success",
                "host-tools": "success",
                "verify-packages": "success",
                "runtime-pack-hosts": "success",
                "loaded-compiler": "success",
                "browser-hosts": "success",
                "doomsharp": "success",
                "open-source-suts": "failure",
                "library-suites": "success",
            })

    def test_failed_library_suites_fail_a_full_run(self):
        with self.assertRaisesRegex(ValueError, "library-suites"):
            RESULTS.verify("full", {
                "impact": "success",
                "docs": "skipped",
                "ci-infrastructure": "skipped",
                "test": "success",
                "compiler": "success",
                "javascript-contracts": "success",
                "timings": "success",
                "package": "success",
                "host-tools": "success",
                "verify-packages": "success",
                "runtime-pack-hosts": "success",
                "loaded-compiler": "success",
                "browser-hosts": "success",
                "doomsharp": "success",
                "open-source-suts": "success",
                "library-suites": "failure",
            })


if __name__ == "__main__":
    unittest.main()

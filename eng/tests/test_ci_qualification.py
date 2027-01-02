# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import hashlib
import importlib.util
import io
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import unittest
from urllib.request import Request
import zipfile


SCRIPT = Path(__file__).resolve().parents[1] / "ci-qualification.py"
SPEC = importlib.util.spec_from_file_location("ci_qualification", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
QUALIFICATION = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = QUALIFICATION
SPEC.loader.exec_module(QUALIFICATION)


def archive(receipt):
    output = io.BytesIO()
    with zipfile.ZipFile(output, "w") as bundle:
        bundle.writestr(QUALIFICATION.RECEIPT_NAME, json.dumps(receipt))
    return output.getvalue()


class CiQualificationTests(unittest.TestCase):
    def test_does_not_forward_authorization_to_artifact_storage(self):
        handler = QUALIFICATION.SafeAuthorizationRedirectHandler()
        request = Request(
            "https://api.github.com/repos/zion-sati/NetWasm/actions/artifacts/42/zip",
            headers={"Authorization": "Bearer secret", "Accept": "application/json"},
        )

        same_origin = handler.redirect_request(
            request, None, 302, "Found", {},
            "https://api.github.com/signed-artifact",
        )
        cross_origin = handler.redirect_request(
            request, None, 302, "Found", {},
            "https://objects.githubusercontent.com/signed-artifact",
        )

        self.assertEqual("Bearer secret", same_origin.get_header("Authorization"))
        self.assertIsNone(cross_origin.get_header("Authorization"))
        self.assertEqual("application/json", cross_origin.get_header("Accept"))

    def test_validates_exact_repository_head_tree_workflow_and_run(self):
        receipt = {
            "schemaVersion": 1,
            "repository": "zion-sati/NetWasm",
            "eventName": "pull_request",
            "pullRequestHead": "head",
            "checkedOutTree": "tree",
            "workflowSha256": "workflow",
            "workflowRunId": "42",
            "loadedCompiler": QUALIFICATION.LOADED_COMPILER_CHECKS,
        }
        QUALIFICATION.validate_receipt(
            receipt,
            repository="zion-sati/NetWasm",
            pull_request_head="head",
            tree="tree",
            workflow_sha256="workflow",
            run_id=42,
        )
        for field in receipt:
            changed = dict(receipt)
            changed[field] = "wrong"
            with self.subTest(field=field), self.assertRaisesRegex(ValueError, "does not match"):
                QUALIFICATION.validate_receipt(
                    changed,
                    repository="zion-sati/NetWasm",
                    pull_request_head="head",
                    tree="tree",
                    workflow_sha256="workflow",
                    run_id=42,
                )

    def test_a_run_without_the_loaded_compiler_on_every_system_does_not_qualify(self):
        receipt = {
            "schemaVersion": 1, "repository": "zion-sati/NetWasm", "eventName": "pull_request", "pullRequestHead": "head",
            "checkedOutTree": "tree", "workflowSha256": "workflow", "workflowRunId": "42",
        }
        for result in ({}, {"loadedCompiler": {}}, {"loadedCompiler": "passed"},
                       {"loadedCompiler": QUALIFICATION.LOADED_COMPILER_CHECKS | {"macos-arm64-packages": ""}}):
            with self.subTest(result=result), self.assertRaisesRegex(ValueError, "loadedCompiler"):
                QUALIFICATION.validate_receipt(
                    receipt | result, repository="zion-sati/NetWasm", pull_request_head="head", tree="tree",
                    workflow_sha256="workflow", run_id=42,
                )

    def test_a_receipt_is_created_only_when_the_loaded_compiler_passed_on_every_system(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "ci.yml").write_text("name: CI\n")
            for arguments in (["init", "-q"], ["add", "ci.yml"],
                              ["-c", "user.name=CI", "-c", "user.email=ci@example.invalid", "commit", "-q", "-m", "workflow"]):
                subprocess.run(["git", "-C", str(root), *arguments], check=True)
            event = {"pull_request": {"number": 7, "head": {"sha": "head"}, "base": {"sha": "base"}}}
            created = QUALIFICATION.create_receipt(root, "zion-sati/NetWasm", event, "42", "1", Path("ci.yml"),
                                                    dict(QUALIFICATION.LOADED_COMPILER_CHECKS))
            QUALIFICATION.validate_receipt(
                created, repository="zion-sati/NetWasm", pull_request_head="head", tree=created["checkedOutTree"],
                workflow_sha256=created["workflowSha256"], run_id=42,
            )
            self.assertEqual({f"{host}-{part}" for host in ("linux-x64", "macos-arm64", "windows-x64")
                              for part in ("packages", "processes", "classes")}, set(QUALIFICATION.LOADED_COMPILER_CHECKS))
            for missing in QUALIFICATION.LOADED_COMPILER_CHECKS:
                result = {name: passed for name, passed in QUALIFICATION.LOADED_COMPILER_CHECKS.items() if name != missing}
                with self.subTest(missing=missing), self.assertRaisesRegex(ValueError, "did not pass on every system"):
                    QUALIFICATION.create_receipt(root, "zion-sati/NetWasm", event, "42", "1", Path("ci.yml"), result)

    def test_archive_rejects_extra_entries_and_large_receipts(self):
        with tempfile.TemporaryFile() as file:
            with zipfile.ZipFile(file, "w") as bundle:
                bundle.writestr(QUALIFICATION.RECEIPT_NAME, "{}")
                bundle.writestr("extra", "bad")
            file.seek(0)
            with self.assertRaisesRegex(ValueError, "unexpected contents"):
                QUALIFICATION.receipt_from_archive(file.read())
        with self.assertRaisesRegex(ValueError, "size limit"):
            QUALIFICATION.receipt_from_archive(archive({
                "padding": "x" * QUALIFICATION.MAX_RECEIPT_BYTES,
            }))

    def test_finds_matching_successful_run_artifact_for_two_parent_merge(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            workflow = Path(".github/workflows/ci.yml")
            (root / workflow).parent.mkdir(parents=True)
            (root / workflow).write_text("name: CI\n")
            receipt = {
                "schemaVersion": 1,
                "repository": "zion-sati/NetWasm",
                "eventName": "pull_request",
                "pullRequestHead": "head",
                "checkedOutTree": "tree",
                "workflowSha256": hashlib.sha256((root / workflow).read_bytes()).hexdigest(),
                "workflowRunId": "42",
                "loadedCompiler": QUALIFICATION.LOADED_COMPILER_CHECKS,
            }
            responses = iter([
                {"workflow_runs": [{"id": 42, "head_sha": "head"}]},
                {"artifacts": [{
                    "name": QUALIFICATION.ARTIFACT_NAME,
                    "expired": False,
                    "archive_download_url": "download",
                }]},
            ])
            original_git = QUALIFICATION.git
            QUALIFICATION.git = lambda _root, *args: {
                ("rev-parse", "HEAD"): "merge",
                ("rev-list", "--parents", "-n", "1", "merge"): "merge base head",
                ("rev-parse", "merge^{tree}"): "tree",
                ("rev-parse", "head^{tree}"): "tree",
            }[args]
            try:
                run_id = QUALIFICATION.find_qualification(
                    root,
                    "zion-sati/NetWasm",
                    workflow,
                    lambda _url: next(responses),
                    lambda _url: archive(receipt),
                )
            finally:
                QUALIFICATION.git = original_git
        self.assertEqual(42, run_id)

    def find(self, receipt_trees, merge_tree="tree", head_tree="behind"):
        """Runs find_qualification over one run per receipt tree, for a merge whose pull request head has head_tree."""
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            workflow = Path(".github/workflows/ci.yml")
            (root / workflow).parent.mkdir(parents=True)
            (root / workflow).write_text("name: CI\n")
            digest = hashlib.sha256((root / workflow).read_bytes()).hexdigest()
            receipts = {
                f"download-{run}": {
                    "schemaVersion": 1,
                    "repository": "zion-sati/NetWasm",
                    "eventName": "pull_request",
                    "pullRequestHead": "head",
                    "checkedOutTree": tree,
                    "workflowSha256": digest,
                    "workflowRunId": str(run),
                    "loadedCompiler": QUALIFICATION.LOADED_COMPILER_CHECKS,
                }
                for run, tree in enumerate(receipt_trees, start=40)
            }
            def api_json(url):
                if "/runs?" in url:
                    return {"workflow_runs": [{"id": run, "head_sha": "head"} for run in range(40, 40 + len(receipt_trees))]}
                run = int(url.split("/runs/")[1].split("/")[0])
                return {"artifacts": [{
                    "name": QUALIFICATION.ARTIFACT_NAME,
                    "expired": False,
                    "archive_download_url": f"download-{run}",
                }]}
            original_git = QUALIFICATION.git
            QUALIFICATION.git = lambda _root, *args: {
                ("rev-parse", "HEAD"): "merge",
                ("rev-list", "--parents", "-n", "1", "merge"): "merge base head",
                ("rev-parse", "merge^{tree}"): merge_tree,
                ("rev-parse", "head^{tree}"): head_tree,
            }[args]
            try:
                return QUALIFICATION.find_qualification(
                    root, "zion-sati/NetWasm", workflow, api_json, lambda url: archive(receipts[url]),
                )
            finally:
                QUALIFICATION.git = original_git

    def test_a_pull_request_behind_its_base_qualifies_the_tree_its_run_tested(self):
        # The pull request's head lacks the base's later commits, but its run tested the merge, whose tree this is.
        self.assertEqual(40, self.find(["tree"]))

    def test_a_run_whose_base_moved_before_the_merge_does_not_qualify_it(self):
        self.assertIsNone(self.find(["older-merge"]))

    def test_a_later_run_that_tested_the_merged_tree_qualifies_it(self):
        self.assertEqual(41, self.find(["older-merge", "tree"]))

    def test_a_receipt_for_the_merged_tree_must_still_match_everything_else(self):
        with self.assertRaises(ValueError):
            QUALIFICATION.validate_receipt(
                {"schemaVersion": 1, "repository": "someone/else", "eventName": "pull_request",
                 "pullRequestHead": "head", "checkedOutTree": "tree", "workflowSha256": "x", "workflowRunId": "40",
                 "loadedCompiler": QUALIFICATION.LOADED_COMPILER_CHECKS},
                repository="zion-sati/NetWasm", pull_request_head="head", tree="tree", workflow_sha256="x", run_id=40,
            )


class FindQualificationAcrossABaseThatMovedTests(unittest.TestCase):
    """A pull request whose base gained commits between its run and its merge, in a real repository."""

    def git(self, *args):
        return subprocess.run(["git", "-C", str(self.root), *args], check=True, capture_output=True, text=True).stdout.strip()

    def commit(self, files, message):
        for path, text in files.items():
            (self.root / path).parent.mkdir(parents=True, exist_ok=True)
            (self.root / path).write_text(text)
        self.git("add", "-A")
        self.git("commit", "-q", "-m", message)
        return self.git("rev-parse", "HEAD")

    def qualify(self, main_change, receipt_base=None):
        with tempfile.TemporaryDirectory() as temporary:
            self.root = Path(temporary)
            self.git("init", "-q", "-b", "main")
            self.git("config", "user.email", "ci@example.invalid")
            self.git("config", "user.name", "CI")
            workflow = Path(".github/workflows/ci.yml")
            base = self.commit({str(workflow): "name: CI\n", "src/A.cs": "class A {}\n", "docs/a.md": "# A\n"}, "base")
            self.git("checkout", "-q", "-b", "feature")
            head = self.commit({"src/B.cs": "class B {}\n"}, "pull request")
            self.git("checkout", "-q", "main")
            run_base = self.commit({"docs/b.md": "# B\n"}, "main before the run")
            # The pull request's run tested head merged onto run_base, a tree no commit here has.
            tested = subprocess.run(["git", "-C", str(self.root), "merge-tree", "--write-tree", run_base, head],
                                    check=True, capture_output=True, text=True).stdout.split("\n", 1)[0]
            self.commit(main_change, "main moves on")
            self.git("merge", "-q", "--no-ff", "-m", "merge", "feature")
            # The run's own test-merge commit is not in this clone, only what rebuilds it.
            receipt = {
                "schemaVersion": 1,
                "repository": "zion-sati/NetWasm",
                "eventName": "pull_request",
                "pullRequestHead": head,
                "pullRequestBase": {"first": base, None: run_base}.get(receipt_base, receipt_base),
                "checkedOutTree": tested,
                "workflowSha256": hashlib.sha256((self.root / workflow).read_bytes()).hexdigest(),
                "workflowRunId": "42",
                "loadedCompiler": QUALIFICATION.LOADED_COMPILER_CHECKS,
            }
            subprocess.run(["git", "-C", str(self.root), "gc", "-q", "--prune=now"], check=True)
            self.assertFalse(QUALIFICATION._has_object(self.root, f"{tested}^{{tree}}"))
            responses = iter([
                {"workflow_runs": [{"id": 42, "head_sha": head}]},
                {"artifacts": [{"name": QUALIFICATION.ARTIFACT_NAME, "expired": False, "archive_download_url": "d"}]},
            ])
            return QUALIFICATION.find_qualification(
                self.root, "zion-sati/NetWasm", workflow, lambda _url: next(responses), lambda _url: archive(receipt),
            )

    def test_documentation_that_landed_meanwhile_keeps_the_run(self):
        self.assertEqual(42, self.qualify({"docs/a.md": "# A, revised\n"}))

    def test_code_that_landed_meanwhile_needs_a_run_of_its_own(self):
        self.assertIsNone(self.qualify({"src/A.cs": "class A { int x; }\n"}))

    def test_documentation_beside_code_needs_a_run_of_its_own(self):
        self.assertIsNone(self.qualify({"docs/a.md": "# A, revised\n", "src/C.cs": "class C {}\n"}))

    def test_a_receipt_whose_base_does_not_rebuild_its_tree_does_not_qualify(self):
        self.assertIsNone(self.qualify({"docs/a.md": "# A, revised\n"}, receipt_base="0" * 40))

    def test_a_receipt_whose_base_rebuilds_another_tree_does_not_qualify(self):
        # A real commit, but head merged onto it is not the tree the receipt says the run tested.
        self.assertIsNone(self.qualify({"docs/a.md": "# A, revised\n"}, receipt_base="first"))


class FindRunQualificationTests(unittest.TestCase):
    """A release reusing a green Validation or Coverage run, in a real repository."""

    def git(self, *args):
        return subprocess.run(["git", "-C", str(self.root), *args], check=True, capture_output=True, text=True).stdout.strip()

    def commit(self, files, message):
        for path, text in files.items():
            (self.root / path).parent.mkdir(parents=True, exist_ok=True)
            (self.root / path).write_text(text)
        self.git("add", "-A")
        self.git("commit", "-q", "-m", message)
        return self.git("rev-parse", "HEAD")

    def find(self, release_change, *, run=None, receipt_change=None, link=None, unrelated=False):
        with tempfile.TemporaryDirectory() as temporary:
            self.root = Path(temporary)
            self.git("init", "-q", "-b", "main")
            self.git("config", "user.email", "ci@example.invalid")
            self.git("config", "user.name", "CI")
            workflow = Path(".github/workflows/coverage.yml")
            tested = self.commit({str(workflow): "name: Coverage\n", "src/A.cs": "class A {}\n",
                                  "docs/a.md": "# A\n", "src/NetWasm.Sdk/Sdk/Sdk.targets": "<Project/>\n"}, "validated")
            receipt = QUALIFICATION.create_run_receipt(self.root, "zion-sati/NetWasm", workflow, "7", "1")
            if unrelated:
                self.git("checkout", "-q", "--orphan", "other")
            if release_change:
                self.commit(release_change, "after validation")
            if link:
                (self.root / link).unlink()
                (self.root / link).symlink_to("elsewhere")
                self.commit({}, "a link")
            receipt.update(receipt_change or {})
            listed = {"id": 7, "conclusion": "success", "event": "push",
                      "head_repository": {"full_name": "zion-sati/NetWasm"}}
            listed.update(run or {})
            runs = "https://api.github.com/repos/zion-sati/NetWasm/actions"
            retained = [{"name": "coverage-qualification", "expired": False, "archive_download_url": "d"}]

            def respond(url):
                if url.startswith(f"{runs}/workflows/coverage.yml/runs?"):
                    return {"workflow_runs": [listed]}
                # The receipt is asked for by name: one page does not list all of a run's artifacts.
                self.assertEqual(f"{runs}/runs/7/artifacts?name=coverage-qualification", url)
                return {"artifacts": retained}

            self.tested = tested
            return QUALIFICATION.find_run_qualification(
                self.root, "zion-sati/NetWasm", workflow, "coverage-qualification", "2026-12-09T00:00:00Z",
                respond, lambda _url: archive(receipt),
            )

    def test_the_validated_commit_itself_is_reused(self):
        self.assertEqual(7, self.find(None))

    def test_release_notes_added_after_validation_keep_the_run(self):
        self.assertEqual(7, self.find({"docs/releases/0.17.2.md": "# 0.17.2\n"}))

    def test_code_added_after_validation_needs_a_run_of_its_own(self):
        self.assertIsNone(self.find({"src/A.cs": "class A { int x; }\n"}))

    TARGETS = "src/NetWasm.Sdk/Sdk/Sdk.targets"

    def test_an_sdk_change_after_validation_keeps_the_run(self):
        self.assertEqual(7, self.find({self.TARGETS: "<Project><!-- --></Project>\n", "docs/a.md": "# B\n"}))

    def test_an_sdk_change_beside_code_needs_a_run_of_its_own(self):
        self.assertIsNone(self.find({self.TARGETS: "<Project><!-- --></Project>\n", "src/A.cs": "class B {}\n"}))

    def test_an_sdk_file_that_is_not_listed_needs_a_run_of_its_own(self):
        self.assertIsNone(self.find({"src/NetWasm.Sdk/Sdk/New.targets": "<Project/>\n"}))

    def test_a_listed_file_that_was_not_there_needs_a_run_of_its_own(self):
        self.assertIsNone(self.find({"src/NetWasm.Sdk/Sdk/Sdk.props": "<Project/>\n"}))

    def test_a_listed_file_that_becomes_a_link_needs_a_run_of_its_own(self):
        self.assertIsNone(self.find({}, link=self.TARGETS))

    def test_an_sdk_change_on_another_line_of_commits_needs_a_run_of_its_own(self):
        self.assertIsNone(self.find({self.TARGETS: "<Project><!-- --></Project>\n"}, unrelated=True))

    def test_nothing_validation_and_coverage_build_reads_a_listed_sdk_file(self):
        """Every tracked file of the compiler test projects, of all projects they reach and of the scripts the
        workflow runs, searched for paths into the SDK: a listed file, or a path that ends in a folder, fails."""
        root = Path(__file__).resolve().parents[2]
        projects = {path for pattern in ("tests/NetWasm.Compiler*/*.csproj", "src/NetWasm.CoreLib/*.csproj",
                                         "tools/NetWasm.TimeZones/*.csproj") for path in root.glob(pattern)}
        reached = set()
        while projects:
            project = projects.pop()
            reached.add(project)
            for name in re.findall(r'[^"<>;\s]+\.csproj', project.read_text(encoding="utf-8")):
                name = re.sub(r"\$\(MSBuild(Project|ThisFile)Directory\)/?", "", name.replace("\\", "/"))
                other = (project.parent / name).resolve()
                if other.is_file() and other not in reached:
                    projects.add(other)
        self.assertGreater(len(reached), 25)
        workflow = ".github/workflows/compiler-tests.yml"
        steps = (root / workflow).read_text(encoding="utf-8") if (root / workflow).is_file() else ""
        scripts = re.findall(r"eng/[\w./-]+\.(?:sh|py)", steps)
        searched = [str(project.parent.relative_to(root)) for project in reached] + [
            *([workflow] if steps else []), *scripts, "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"]
        found = subprocess.run(
            ["git", "-C", str(root), "grep", "-h", "-o", "-I", "-E",
             r"NetWasm\.Sdk[/\\\"'][A-Za-z0-9_./\\-]*|qualify-sdk-consumers", "--", *sorted(set(searched))],
            capture_output=True, text=True, check=True).stdout.split("\n")
        read = {f"src/{name}".replace("\\", "/") for name in found if name}
        self.assertIn("src/NetWasm.Sdk/Sdk/NetWasm.Toolchain.targets", read)
        for name in read:
            self.assertTrue(name.endswith((".props", ".targets", ".mjs", ".template", ".globalconfig", ".LICENSE.txt")), name)
            self.assertNotIn(name, QUALIFICATION.SDK_ONLY_FILES)

    def test_ci_runs_the_architecture_test_that_reads_all_build_files(self):
        root = Path(__file__).resolve().parents[2]
        listed = (root / "eng/compiler-test-pr-tier.txt").read_text(encoding="utf-8").split("\n")
        self.assertIn("NetWasm.Compiler.Tests.CompilerArchitectureTests", listed)

    def test_every_listed_sdk_file_exists(self):
        root = Path(__file__).resolve().parents[2]
        self.assertEqual([], [path for path in QUALIFICATION.SDK_ONLY_FILES if not (root / path).is_file()])

    def test_a_workflow_change_after_validation_needs_a_run_of_its_own(self):
        self.assertIsNone(self.find({".github/workflows/coverage.yml": "name: Coverage, changed\n"}))

    def test_only_green_push_or_dispatch_runs_of_this_repository_count(self):
        self.assertIsNone(self.find(None, run={"conclusion": "failure"}))
        self.assertIsNone(self.find(None, run={"event": "pull_request"}))
        self.assertIsNone(self.find(None, run={"head_repository": {"full_name": "someone/fork"}}))

    def test_a_commit_this_clone_cannot_get_is_not_reused(self):
        self.assertIsNone(self.find(None, receipt_change={"testedCommit": "1" * 40}))

    def test_a_receipt_for_another_run_or_tree_fails_loudly(self):
        with self.assertRaises(ValueError):
            self.find(None, receipt_change={"workflowRunId": "8"})
        with self.assertRaises(ValueError):
            self.find(None, receipt_change={"testedTree": "2" * 40})
        with self.assertRaises(ValueError):
            self.find(None, receipt_change={"workflowSha256": "3" * 64})


if __name__ == "__main__":
    unittest.main()

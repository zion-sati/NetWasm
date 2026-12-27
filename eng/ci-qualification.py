#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Create and resolve exact-tree NetWasm CI qualification receipts: a pull request's CI run, which a push to main
may reuse, and a whole Validation or Coverage run, which a release may reuse."""

from __future__ import annotations

import argparse
import hashlib
import importlib.util
import re
import json
import os
from pathlib import Path
import subprocess
import sys
from typing import Callable
from urllib.parse import urlencode, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener
import zipfile
from io import BytesIO


SCHEMA_VERSION = 1
ARTIFACT_NAME = "ci-qualification"
RECEIPT_NAME = "ci-qualification.json"
MAX_RECEIPT_BYTES = 64 * 1024


# The loaded compiler starts, ends and shares files by the rules of each system, so a run qualifies only with all of them.
LOADED_COMPILER_CHECKS = {
    f"{host}-{part}": "passed"
    for host in ("linux-x64", "macos-arm64", "windows-x64")
    for part in ("packages", "processes", "classes")
}


def git(root: Path, *arguments: str) -> str:
    return subprocess.check_output(
        ["git", "-C", str(root), *arguments],
        text=True,
    ).strip()


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def create_receipt(
    root: Path,
    repository: str,
    event: dict[str, object],
    run_id: str,
    run_attempt: str,
    workflow: Path,
    loaded_compiler: dict[str, object],
) -> dict[str, object]:
    if loaded_compiler != LOADED_COMPILER_CHECKS:
        raise ValueError(f"the loaded compiler did not pass on every system: {loaded_compiler}")
    pull_request = event.get("pull_request")
    if not isinstance(pull_request, dict):
        raise ValueError("qualification receipts can only be created by pull-request runs")
    head = pull_request.get("head")
    base = pull_request.get("base")
    if not isinstance(head, dict) or not isinstance(base, dict):
        raise ValueError("pull-request event is missing head/base identities")

    commit = git(root, "rev-parse", "HEAD")
    return {
        "schemaVersion": SCHEMA_VERSION,
        "repository": repository,
        "eventName": "pull_request",
        "pullRequest": pull_request.get("number"),
        "pullRequestHead": head.get("sha"),
        "pullRequestBase": base.get("sha"),
        "checkedOutCommit": commit,
        "checkedOutTree": git(root, "rev-parse", f"{commit}^{{tree}}"),
        "workflowSha256": sha256(root / workflow),
        "workflowRunId": str(run_id),
        "workflowRunAttempt": str(run_attempt),
        "loadedCompiler": loaded_compiler,
    }


def validate_receipt(
    receipt: dict[str, object],
    *,
    repository: str,
    pull_request_head: str,
    tree: str,
    workflow_sha256: str,
    run_id: int,
) -> None:
    expected = {
        "schemaVersion": SCHEMA_VERSION,
        "repository": repository,
        "eventName": "pull_request",
        "pullRequestHead": pull_request_head,
        "checkedOutTree": tree,
        "workflowSha256": workflow_sha256,
        "workflowRunId": str(run_id),
        "loadedCompiler": LOADED_COMPILER_CHECKS,
    }
    mismatches = {
        name: (receipt.get(name), value)
        for name, value in expected.items()
        if receipt.get(name) != value
    }
    if mismatches:
        raise ValueError(f"qualification receipt does not match the merge: {mismatches}")


class SafeAuthorizationRedirectHandler(HTTPRedirectHandler):
    """Keep GitHub credentials off cross-origin artifact redirects."""

    def redirect_request(self, request, fp, code, message, headers, new_url):
        redirected = super().redirect_request(
            request, fp, code, message, headers, new_url,
        )
        if (
            redirected is not None
            and urlsplit(request.full_url).netloc != urlsplit(new_url).netloc
        ):
            redirected.remove_header("Authorization")
        return redirected


class GitHubApi:
    def __init__(self, token: str) -> None:
        if not token:
            raise ValueError("GITHUB_TOKEN is required to resolve CI qualification")
        self.headers = {
            "Accept": "application/vnd.github+json",
            "Authorization": f"Bearer {token}",
            "X-GitHub-Api-Version": "2022-11-28",
            "User-Agent": "NetWasm-CI",
        }
        self.opener = build_opener(SafeAuthorizationRedirectHandler())

    def bytes(self, url: str) -> bytes:
        with self.opener.open(Request(url, headers=self.headers), timeout=30) as response:
            return response.read()

    def json(self, url: str) -> dict[str, object]:
        return json.loads(self.bytes(url))


def receipt_from_archive(archive: bytes) -> dict[str, object]:
    with zipfile.ZipFile(BytesIO(archive)) as bundle:
        names = bundle.namelist()
        if names != [RECEIPT_NAME]:
            raise ValueError(f"qualification artifact has unexpected contents: {names}")
        if bundle.getinfo(RECEIPT_NAME).file_size > MAX_RECEIPT_BYTES:
            raise ValueError("qualification receipt exceeds the size limit")
        data = bundle.read(RECEIPT_NAME)
    value = json.loads(data)
    if not isinstance(value, dict):
        raise ValueError("qualification receipt is not a JSON object")
    return value


def _impact_classifier():
    """eng/classify-ci-impact.py, the fail-closed classifier pull requests use."""
    path = Path(__file__).with_name("classify-ci-impact.py")
    spec = importlib.util.spec_from_file_location("classify_ci_impact", path)
    if spec is None or spec.loader is None:
        raise ValueError(f"cannot load {path}")
    module = sys.modules.get(spec.name)
    if module is None:
        module = importlib.util.module_from_spec(spec)
        # Registered first: its dataclasses look their module up while the module runs.
        sys.modules[spec.name] = module
        spec.loader.exec_module(module)
    return module


def _has_object(root: Path, name: str) -> bool:
    return subprocess.run(
        ["git", "-C", str(root), "cat-file", "-e", name], capture_output=True,
    ).returncode == 0


def tested_tree(root: Path, receipt: dict[str, object], pull_request_head: str) -> str | None:
    """The tree the receipt's run tested, as a local object: the pull request's head merged onto the base the run
    recorded, rebuilt with git merge-tree, and only if that is exactly the tree the receipt names."""
    tree = receipt.get("checkedOutTree")
    base = receipt.get("pullRequestBase")
    if not isinstance(tree, str) or not re.fullmatch(r"[0-9a-f]{40}", tree):
        return None
    if _has_object(root, f"{tree}^{{tree}}"):
        return tree
    if not isinstance(base, str) or not _has_object(root, f"{base}^{{commit}}"):
        return None
    merged = subprocess.run(
        ["git", "-C", str(root), "merge-tree", "--write-tree", base, pull_request_head],
        capture_output=True, text=True,
    )
    if merged.returncode != 0:
        return None
    rebuilt = merged.stdout.split("\n", 1)[0].strip()
    return tree if rebuilt == tree else None


# Files of the SDK package and its checks. Validation and Coverage build the compiler, CoreLib and the runtime and run
# the compiler test projects, which don't use these: the CI of the released commit tests them. One architecture test
# reads all build files, these too; it is in CI's own list (compiler-test-pr-tier.txt). Named one by one, so a new file
# needs a run of its own until it is listed. A test looks for what those projects read of the SDK.
SDK_ONLY_FILES = frozenset({
    "eng/qualify-sdk-consumers.sh",
    "src/NetWasm.Sdk/Sdk/HttpServiceExports.cs.template",
    "src/NetWasm.Sdk/Sdk/NetWasm.App.PackagePruning.props",
    "src/NetWasm.Sdk/Sdk/NetWasm.FrameworkReferences.targets",
    "src/NetWasm.Sdk/Sdk/NetWasm.HttpService.targets",
    "src/NetWasm.Sdk/Sdk/NetWasm.NativeLibraries.targets",
    "src/NetWasm.Sdk/Sdk/Sdk.props",
    "src/NetWasm.Sdk/Sdk/Sdk.targets",
    "src/NetWasm.Sdk/Sdk/netwasm-dev-server.mjs",
    "src/NetWasm.Sdk/Sdk/netwasm-dev-server.test.mjs",
    "src/NetWasm.Sdk/Sdk/netwasm-serve.mjs",
})


def _is_ancestor(root: Path, earlier: str, later: str) -> bool:
    return subprocess.run(
        ["git", "-C", str(root), "merge-base", "--is-ancestor", earlier, later], capture_output=True,
    ).returncode == 0


def only_sdk_files_between(root: Path, tested: str, target: str) -> bool:
    """True when target follows the tested commit and the whole git diff between them changes files of
    SDK_ONLY_FILES that both have, and otherwise documentation only."""
    if not _is_ancestor(root, tested, target):
        return False
    classifier = _impact_classifier()
    rest = []
    for change in classifier.collect_changes(root, tested, target):
        if change.path not in SDK_ONLY_FILES:
            rest.append(change)
        elif not {change.previous_mode, change.current_mode} <= classifier.REGULAR_FILE_MODES:
            return False
    return not rest or classifier.classify(rest) == "docs"


def only_documentation_between(root: Path, tested: str, target: str) -> bool:
    """True when git diff between the tested tree and the target changes documentation only, under the same
    fail-closed classification pull requests use; anything else needs its own run."""
    classifier = _impact_classifier()
    return classifier.classify(classifier.collect_changes(root, tested, target)) == "docs"


def find_qualification(
    root: Path,
    repository: str,
    workflow: Path,
    api_json: Callable[[str], dict[str, object]],
    api_bytes: Callable[[str], bytes],
) -> int | None:
    commit = git(root, "rev-parse", "HEAD")
    parents = git(root, "rev-list", "--parents", "-n", "1", commit).split()[1:]
    if len(parents) != 2:
        return None
    pull_request_head = parents[1]
    # The pull request's run tested the pull request merged into its base at that time, and its receipt names that
    # tree. It qualifies this merge when that tree is this merge's tree, whether or not the pull request's own head
    # already held the base.
    tree = git(root, "rev-parse", f"{commit}^{{tree}}")

    query = urlencode({
        "event": "pull_request",
        "status": "success",
        "head_sha": pull_request_head,
        "per_page": 20,
    })
    runs_url = f"https://api.github.com/repos/{repository}/actions/workflows/{workflow.name}/runs?{query}"
    runs = api_json(runs_url).get("workflow_runs", [])
    if not isinstance(runs, list):
        raise ValueError("GitHub workflow-runs response is malformed")
    workflow_digest = sha256(root / workflow)
    for run in runs:
        if not isinstance(run, dict) or run.get("head_sha") != pull_request_head:
            continue
        run_id = run.get("id")
        if not isinstance(run_id, int):
            continue
        artifacts_url = f"https://api.github.com/repos/{repository}/actions/runs/{run_id}/artifacts"
        artifacts = api_json(artifacts_url).get("artifacts", [])
        if not isinstance(artifacts, list):
            continue
        for artifact in artifacts:
            if not isinstance(artifact, dict) or artifact.get("name") != ARTIFACT_NAME:
                continue
            if artifact.get("expired") is True:
                continue
            download = artifact.get("archive_download_url")
            if not isinstance(download, str):
                continue
            receipt = receipt_from_archive(api_bytes(download))
            receipt_tree = receipt.get("checkedOutTree")
            if receipt_tree != tree:
                # The base moved before the merge, so the run tested another tree. It still qualifies this merge
                # when git diff from the tree it tested to this one changes documentation only.
                tested = tested_tree(root, receipt, pull_request_head)
                if tested is None or not only_documentation_between(root, tested, commit):
                    continue
            validate_receipt(
                receipt,
                repository=repository,
                pull_request_head=pull_request_head,
                tree=receipt_tree if isinstance(receipt_tree, str) else "",
                workflow_sha256=workflow_digest,
                run_id=run_id,
            )
            return run_id
    return None


RUN_RECEIPT_KIND = "workflow-run"
HEX_COMMIT = re.compile(r"[0-9a-f]{40}")


def create_run_receipt(
    root: Path, repository: str, workflow: Path, run_id: str, run_attempt: str,
) -> dict[str, object]:
    """What a whole Validation or Coverage run tested: the commit and tree checked out at root."""
    commit = git(root, "rev-parse", "HEAD")
    return {
        "schemaVersion": SCHEMA_VERSION,
        "kind": RUN_RECEIPT_KIND,
        "repository": repository,
        "workflow": workflow.as_posix(),
        "workflowSha256": sha256(root / workflow),
        "testedCommit": commit,
        "testedTree": git(root, "rev-parse", f"{commit}^{{tree}}"),
        "workflowRunId": str(run_id),
        "workflowRunAttempt": str(run_attempt),
    }


def _workflow_digest_at(root: Path, commit: str, workflow: Path) -> str | None:
    shown = subprocess.run(
        ["git", "-C", str(root), "show", f"{commit}:{workflow.as_posix()}"], capture_output=True,
    )
    return hashlib.sha256(shown.stdout).hexdigest() if shown.returncode == 0 else None


def _local_commit(root: Path, commit: str) -> bool:
    if _has_object(root, f"{commit}^{{commit}}"):
        return True
    fetched = subprocess.run(
        ["git", "-C", str(root), "fetch", "-q", "--no-tags", "origin", commit], capture_output=True,
    )
    return fetched.returncode == 0 and _has_object(root, f"{commit}^{{commit}}")


def find_run_qualification(
    root: Path,
    repository: str,
    workflow: Path,
    artifact: str,
    oldest: str,
    api_json: Callable[[str], dict[str, object]],
    api_bytes: Callable[[str], bytes],
) -> int | None:
    """A green run of workflow in this repository, started at or after oldest (an ISO 8601 time), whose receipt says
    it tested the commit checked out at root, or a commit whose git diff to it changes nothing the run tests:
    documentation, or files of SDK_ONLY_FILES."""
    source = git(root, "rev-parse", "HEAD")
    source_tree = git(root, "rev-parse", f"{source}^{{tree}}")
    query = urlencode({"status": "success", "created": f">={oldest}", "per_page": 30})
    runs_url = f"https://api.github.com/repos/{repository}/actions/workflows/{workflow.name}/runs?{query}"
    runs = api_json(runs_url).get("workflow_runs", [])
    if not isinstance(runs, list):
        raise ValueError("GitHub workflow-runs response is malformed")
    for run in runs:
        if not isinstance(run, dict) or run.get("conclusion") != "success":
            continue
        if run.get("event") not in ("push", "workflow_dispatch"):
            continue
        if (run.get("head_repository") or {}).get("full_name") != repository:
            continue
        run_id = run.get("id")
        if not isinstance(run_id, int):
            continue
        # By name: a run has far more artifacts than one page lists.
        artifacts = api_json(
            f"https://api.github.com/repos/{repository}/actions/runs/{run_id}/artifacts?{urlencode({'name': artifact})}"
        ).get("artifacts", [])
        if not isinstance(artifacts, list):
            continue
        for entry in artifacts:
            if not isinstance(entry, dict) or entry.get("name") != artifact or entry.get("expired") is True:
                continue
            download = entry.get("archive_download_url")
            if not isinstance(download, str):
                continue
            receipt = receipt_from_archive(api_bytes(download))
            expected = {
                "schemaVersion": SCHEMA_VERSION,
                "kind": RUN_RECEIPT_KIND,
                "repository": repository,
                "workflow": workflow.as_posix(),
                "workflowRunId": str(run_id),
            }
            if any(receipt.get(name) != value for name, value in expected.items()):
                raise ValueError(f"run receipt does not match its run {run_id}: {receipt}")
            tested = receipt.get("testedCommit")
            if not isinstance(tested, str) or not HEX_COMMIT.fullmatch(tested) or not _local_commit(root, tested):
                continue
            # The receipt must describe the commit it names.
            if (git(root, "rev-parse", f"{tested}^{{tree}}") != receipt.get("testedTree")
                    or _workflow_digest_at(root, tested, workflow) != receipt.get("workflowSha256")):
                raise ValueError(f"run receipt of {run_id} does not describe {tested}")
            if (receipt.get("testedTree") == source_tree or only_documentation_between(root, tested, source)
                    or only_sdk_files_between(root, tested, source)):
                return run_id
    return None


def main() -> int:
    parser = argparse.ArgumentParser()
    subparsers = parser.add_subparsers(dest="command", required=True)
    create = subparsers.add_parser("create")
    create.add_argument("--root", type=Path, default=Path.cwd())
    create.add_argument("--repository", required=True)
    create.add_argument("--event", type=Path, required=True)
    create.add_argument("--run-id", required=True)
    create.add_argument("--run-attempt", required=True)
    create.add_argument("--workflow", type=Path, required=True)
    create.add_argument("--loaded-compiler", required=True, type=json.loads,
                        help="JSON with what the job that checks it passed, by system and part")
    create.add_argument("--output", type=Path, required=True)
    find = subparsers.add_parser("find")
    find.add_argument("--root", type=Path, default=Path.cwd())
    find.add_argument("--repository", required=True)
    find.add_argument("--workflow", type=Path, required=True)
    create_run = subparsers.add_parser("create-run")
    create_run.add_argument("--root", type=Path, default=Path.cwd())
    create_run.add_argument("--repository", required=True)
    create_run.add_argument("--workflow", type=Path, required=True)
    create_run.add_argument("--run-id", required=True)
    create_run.add_argument("--run-attempt", required=True)
    create_run.add_argument("--output", type=Path, required=True)
    find_run = subparsers.add_parser("find-run")
    find_run.add_argument("--root", type=Path, default=Path.cwd())
    find_run.add_argument("--repository", required=True)
    find_run.add_argument("--workflow", type=Path, required=True)
    find_run.add_argument("--artifact", required=True)
    find_run.add_argument("--oldest", required=True, help="ISO 8601 time; older runs are not reused")
    args = parser.parse_args()

    try:
        if args.command == "create":
            event = json.loads(args.event.read_text(encoding="utf-8"))
            receipt = create_receipt(
                args.root.resolve(), args.repository, event,
                args.run_id, args.run_attempt, args.workflow, args.loaded_compiler,
            )
            args.output.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
            return 0
        if args.command == "create-run":
            receipt = create_run_receipt(
                args.root.resolve(), args.repository, args.workflow, args.run_id, args.run_attempt,
            )
            args.output.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
            return 0
        api = GitHubApi(os.environ.get("GITHUB_TOKEN", ""))
        if args.command == "find-run":
            run_id = find_run_qualification(
                args.root.resolve(), args.repository, args.workflow, args.artifact, args.oldest,
                api.json, api.bytes,
            )
        else:
            run_id = find_qualification(
                args.root.resolve(), args.repository, args.workflow,
                api.json, api.bytes,
            )
        if run_id is None:
            return 1
        print(run_id)
        return 0
    except (OSError, ValueError, json.JSONDecodeError, zipfile.BadZipFile) as error:
        print(f"CI qualification unavailable: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())

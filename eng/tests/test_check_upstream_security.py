# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import contextlib
import importlib.util
import io
import json
from pathlib import Path
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("check_upstream_security", ROOT / "eng" / "check-upstream-security.py")
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)
COMMIT = "0123456789abcdef0123456789abcdef01234567"


class Sources:
    """The four sources, with nothing to report until a test changes one."""

    def __init__(self) -> None:
        self.advisories: dict[str, list[str]] = {}
        self.queries: list[dict[str, object]] = []
        self.node = [
            {"version": "v27.0.0", "date": "2026-05-01", "security": True},
            {"version": "v26.3.0", "date": "2026-04-01", "security": False},
            {"version": "v26.2.0", "date": "2026-03-01", "security": True},
        ]
        self.dotnet = {
            "latest-release": "11.0.1",
            "releases": [
                {"release-version": "11.0.1", "release-date": "2026-03-01", "security": True, "cve-list": []},
                {"release-version": "11.0.0", "release-date": "2026-02-01", "security": True, "cve-list": []},
                {"release-version": "11.0.0-rc.2", "release-date": "2026-01-01", "security": True, "cve-list": []},
            ],
        }
        self.vendored = {"brotli": "1.1.1\nhttps://example.com\n", "zlib-ng": "v2.2.5\nabc\n"}
        self.dropped_answers = 0

    def __call__(self, url: str, body: bytes | None) -> bytes:
        if url == MODULE.OSV:
            queries = json.loads(body)["queries"]
            self.queries += queries
            results = [{"vulns": [{"id": item} for item in self.advisories[key]]} if (key := self.key(query)) in self.advisories else {}
                       for query in queries]
            return json.dumps({"results": results[self.dropped_answers:]}).encode()
        if url == MODULE.NODE:
            return json.dumps(self.node).encode()
        if url == "https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json":
            return json.dumps(self.dotnet).encode()
        for library, text in self.vendored.items():
            if url == f"https://raw.githubusercontent.com/dotnet/runtime/v{self.dotnet['latest-release']}/src/native/external/{library}-version.txt":
                return text.encode()
        raise AssertionError(f"Unexpected request: {url}")

    @staticmethod
    def key(query: dict[str, object]) -> str:
        package = query.get("package", {})
        return query.get("commit") or package.get("purl") or f"{package['name']} {query['version']}"


class CheckUpstreamSecurityTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.pins = {"net": "11.0.1", "node": "26.2.0", "brotli": "1.1.1", "zlib": "2.2.5", "linker": COMMIT, "zones": "2026a",
                     "json": "13.0.1"}
        components = {
            "dotnet-runtime": ("net", "pkg:github/dotnet/runtime@v{version}"),
            "node": ("node", "pkg:github/nodejs/node@v{version}"),
            "brotli": ("brotli", "pkg:github/google/brotli@v{version}"),
            "zlib-ng": ("zlib", "pkg:github/zlib-ng/zlib-ng@{version}"),
            "linker": ("linker", "pkg:github/llvm/llvm-project@{version}"),
            "zones": ("zones", "pkg:generic/tzdata@{version}"),
            "json": ("json", "pkg:nuget/Newtonsoft.Json@{version}"),
        }
        self.write("eng/release-sbom-rules.json", {"components": {
            name: {"version": {"file": "pins.json", "key": key}, "purl": purl} for name, (key, purl) in components.items()}})
        self.write(MODULE.CLOSURES[0], {"selectedPackagePaths": [{"name": "@scope/tool", "version": "1.0.0"}]})
        self.write(MODULE.CLOSURES[1], {"selectedPackagePaths": [{"name": "bundler", "version": "2.0.0"}]})
        self.write(MODULE.CLOSURES[2], {"package": {"name": "optimizer", "version": "3.0.0"}})
        self.write("eng/upstream-advisories.json", {})
        self.sources = Sources()

    def write(self, name: str, value: object) -> None:
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(value), encoding="utf-8")

    def run_check(self) -> tuple[int, list[str]]:
        self.write("pins.json", self.pins)
        with contextlib.redirect_stdout(io.StringIO()) as output:
            code = MODULE.main(["--source-root", str(self.root)], self.sources)
        lines = output.getvalue().splitlines()
        self.assertEqual(f"{len(lines) - 1} to look at. No source lists advisories for: zones 2026a.", lines[-1])
        return code, lines[:-1]

    def test_current_parts_pass_and_every_part_is_asked_for_in_the_form_osv_answers(self) -> None:
        self.assertEqual((0, []), self.run_check())
        self.assertEqual({
            "github.com/dotnet/runtime v11.0.1", "github.com/nodejs/node v26.2.0", "github.com/google/brotli v1.1.1",
            "github.com/zlib-ng/zlib-ng 2.2.5", COMMIT, "pkg:nuget/Newtonsoft.Json@13.0.1", "pkg:npm/%40scope/tool@1.0.0",
            "pkg:npm/bundler@2.0.0", "pkg:npm/optimizer@3.0.0",
        }, {Sources.key(query) for query in self.sources.queries})
        self.assertTrue(all(query["package"]["ecosystem"] == "GIT" for query in self.sources.queries if "version" in query))

    def test_an_advisory_names_every_part_it_affects(self) -> None:
        self.sources.advisories = {"pkg:npm/bundler@2.0.0": ["GHSA-1"], "pkg:npm/%40scope/tool@1.0.0": ["GHSA-1"], COMMIT: ["CVE-2"]}
        code, problems = self.run_check()
        self.assertEqual(1, code)
        self.assertEqual([
            f"linker {COMMIT}: CVE-2, https://osv.dev/vulnerability/CVE-2",
            "npm @scope/tool 1.0.0, npm bundler 2.0.0: GHSA-1, https://osv.dev/vulnerability/GHSA-1",
        ], problems)

    def test_an_accepted_advisory_is_silent_until_it_matches_nothing(self) -> None:
        self.write("eng/upstream-advisories.json", {"GHSA-1": "The affected command is not shipped."})
        self.sources.advisories = {"pkg:npm/bundler@2.0.0": ["GHSA-1"]}
        self.assertEqual((0, []), self.run_check())
        self.sources.advisories = {}
        self.assertEqual((1, ["eng/upstream-advisories.json: GHSA-1 matches no pinned part; remove it"]), self.run_check())

    def test_only_newer_security_releases_of_the_same_node_major_count(self) -> None:
        self.sources.node.insert(1, {"version": "v26.10.0", "date": "2026-04-02", "security": True})
        self.assertEqual((1, ["Node.js 26.2.0: 26.10.0 of 2026-04-02 is a security release"]), self.run_check())
        self.pins["node"] = "26.10.0"
        self.assertEqual((0, []), self.run_check())

    def test_newer_dotnet_security_releases_and_their_vendored_libraries_count(self) -> None:
        self.sources.dotnet["latest-release"] = "11.0.2"
        self.sources.dotnet["releases"].insert(0, {"release-version": "11.0.2", "release-date": "2026-04-14", "security": True,
                                                   "cve-list": [{"cve-id": "CVE-3"}, {"cve-id": "CVE-4"}]})
        self.sources.vendored["brotli"] = "\ufeffv1.1.2\n"
        self.assertEqual((1, [".NET 11.0.1: 11.0.2 of 2026-04-14 is a security release (CVE-3, CVE-4)",
                              "brotli 1.1.1: .NET 11.0.2 vendors 1.1.2"]), self.run_check())

    def test_a_release_without_security_fixes_does_not_count(self) -> None:
        self.sources.dotnet["releases"].insert(0, {"release-version": "11.0.2", "release-date": "2026-04-14", "security": False})
        self.assertEqual((0, []), self.run_check())

    def test_a_preview_pin_is_older_than_its_release(self) -> None:
        self.pins["net"] = "11.0.0-rc.2"
        _, problems = self.run_check()
        self.assertEqual([".NET 11.0.0-rc.2: 11.0.1", ".NET 11.0.0-rc.2: 11.0.0"], [item.split(" of ")[0] for item in problems])

    def test_unreadable_answers_stop_the_run(self) -> None:
        def unknown_node(sources: Sources) -> None:
            sources.node = sources.node[:2]

        def unknown_dotnet(sources: Sources) -> None:
            sources.dotnet["releases"] = sources.dotnet["releases"][1:]

        def unnamed_library(sources: Sources) -> None:
            sources.vendored["zlib-ng"] = "see the release page\n"

        def lost_answer(sources: Sources) -> None:
            sources.dropped_answers = 1

        for change, message in ((unknown_node, "Node.js lists no release"), (unknown_dotnet, ".NET lists no release"),
                                (unnamed_library, "names no version of zlib-ng"), (lost_answer, "different number of queries")):
            with self.subTest(change.__name__):
                self.sources = Sources()
                change(self.sources)
                with self.assertRaisesRegex(ValueError, message):
                    self.run_check()

    def test_an_empty_closure_stops_the_run(self) -> None:
        self.write(MODULE.CLOSURES[1], {"selectedPackagePaths": []})
        with self.assertRaisesRegex(ValueError, "lists no npm package"):
            self.run_check()

    def test_the_repository_files_have_the_shape_the_check_reads(self) -> None:
        self.assertIn("openssl", MODULE.load_pins(ROOT))
        self.assertGreater(len(MODULE.shipped_npm_packages(ROOT, MODULE.CLOSURES)), 40)
        reasons = json.loads((ROOT / "eng/upstream-advisories.json").read_text(encoding="utf-8"))
        self.assertTrue(all(isinstance(reason, str) and reason for reason in reasons.values()))


if __name__ == "__main__":
    unittest.main()

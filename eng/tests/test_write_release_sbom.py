# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import contextlib
import importlib.util
import io
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock
import zipfile


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "eng" / "write-release-sbom.py"
SPEC = importlib.util.spec_from_file_location("write_release_sbom", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)
CREATED = "2026-01-31T00:00:00Z"


class WriteReleaseSbomTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        (self.root / "pins.json").write_text(json.dumps({"codec": {"version": "1.2.3"}}), encoding="utf-8")
        (self.root / "collector.txt").write_text("v4.5\nabc\n", encoding="utf-8")
        self.manifest = {
            "repositoryUrl": "https://github.com/example/product",
            "releaseVersion": "9.0.0",
            "releaseTag": "v9.0.0",
            "packages": ["Product.Native", "Product.Tools"],
        }
        self.rules = {
            "components": {
                "codec": {"name": "Codec", "supplier": "Organization: Codec", "license": "MIT",
                          "version": {"file": "pins.json", "key": "codec.version"},
                          "purl": "pkg:generic/codec@{version}", "cpe": "cpe:2.3:a:codec:codec:{version}:*:*:*:*:*:*:*"},
                "collector": {"name": "Collector", "supplier": "Organization: Collector", "license": "MIT",
                              "version": {"file": "collector.txt", "pattern": "\\Av([0-9.]+)"},
                              "purl": "pkg:generic/collector@{version}", "comment": "Compiled in."},
            },
            "files": [
                {"packages": ["Product.Native"], "paths": ["native/*.a"], "components": ["codec", "collector"]},
                {"packages": ["Product.Tools"], "paths": ["tools/node_modules/*"], "npm": True, "components": []},
                {"packages": ["*"], "paths": ["*/Product.*.dll"], "components": []},
            ],
        }
        self.write("Product.Native", {"native/libcodec.a": b"", "lib/Product.Native.dll": b"", "README.md": b""})
        self.write("Product.Tools", {
            "tools/node_modules/plain/package.json": json.dumps({"name": "plain", "version": "1.0.0", "license": "MIT"}),
            "tools/node_modules/plain/index.js": b"",
            "tools/node_modules/plain/dist/package.json": json.dumps({"type": "module"}),
            "tools/node_modules/@scope/part/package.json": json.dumps({"name": "@scope/part", "version": "2.0.0"}),
        })

    def write(self, package: str, files: dict[str, str | bytes]) -> None:
        with zipfile.ZipFile(self.root / f"{package}.9.0.0.nupkg", "w") as archive:
            for name, content in files.items():
                archive.writestr(name, content)

    def test_the_rules_name_each_assembly_taken_from_microsoft(self) -> None:
        rules = json.loads((ROOT / "eng" / "release-sbom-rules.json").read_text(encoding="utf-8"))
        listed = [path for rule in rules["files"] if rule["components"] == ["dotnet-assemblies"] for path in rule["paths"]]
        taken = [
            f"*/{project.parent.name}.dll" for project in (ROOT / "src" / "libraries").glob("*/*.csproj")
            if "<NetWasmMicrosoftAssembly>true</NetWasmMicrosoftAssembly>" in project.read_text(encoding="utf-8")
        ]
        self.assertEqual(sorted(taken), sorted(listed))

    def create(self) -> dict[str, object]:
        return MODULE.create_sbom(self.manifest, self.root, self.root, self.rules, CREATED)

    def contents(self, sbom: dict[str, object]) -> dict[str, list[str]]:
        names = {package["SPDXID"]: package["name"] for package in sbom["packages"]}
        found: dict[str, list[str]] = {}
        for relationship in sbom["relationships"]:
            if relationship["relationshipType"] == "CONTAINS":
                found.setdefault(names[relationship["spdxElementId"]], []).append(names[relationship["relatedSpdxElement"]])
        return {package: sorted(parts) for package, parts in found.items()}

    def test_lists_what_each_package_holds_at_its_pinned_version(self) -> None:
        sbom = self.create()

        self.assertEqual(
            {"Product.Native": ["Codec", "Collector"], "Product.Tools": ["@scope/part", "plain"]}, self.contents(sbom))
        parts = {package["name"]: package for package in sbom["packages"]}
        self.assertEqual("1.2.3", parts["Codec"]["versionInfo"])
        self.assertEqual("4.5", parts["Collector"]["versionInfo"])
        self.assertEqual("Compiled in.", parts["Collector"]["comment"])
        self.assertEqual(
            ["pkg:generic/codec@1.2.3", "cpe:2.3:a:codec:codec:1.2.3:*:*:*:*:*:*:*"],
            [reference["referenceLocator"] for reference in parts["Codec"]["externalRefs"]])
        self.assertEqual("pkg:npm/%40scope/part@2.0.0", parts["@scope/part"]["externalRefs"][0]["referenceLocator"])
        self.assertEqual("NOASSERTION", parts["@scope/part"]["licenseDeclared"])
        self.assertEqual("9.0.0", parts["Product.Native"]["versionInfo"])

    def test_describes_every_package_with_distinct_resolvable_identifiers(self) -> None:
        sbom = self.create()
        identifiers = [package["SPDXID"] for package in sbom["packages"]]

        self.assertEqual(len(identifiers), len(set(identifiers)))
        for identifier in identifiers:
            self.assertRegex(identifier, r"\ASPDXRef-[A-Za-z0-9.-]+\Z")
        related = {relationship["relatedSpdxElement"] for relationship in sbom["relationships"]}
        self.assertEqual(set(identifiers), related)
        self.assertEqual("SPDX-2.3", sbom["spdxVersion"])
        self.assertEqual(CREATED, sbom["creationInfo"]["created"])

    def test_the_namespace_follows_the_contents(self) -> None:
        first = self.create()
        self.assertEqual(first, self.create())
        (self.root / "collector.txt").write_text("v4.6\n", encoding="utf-8")

        self.assertNotEqual(first["documentNamespace"], self.create()["documentNamespace"])

    def test_code_no_rule_describes_fails(self) -> None:
        for name in ("native/other.so.1", "tools/bin/helper", "tools/new.wasm", "lib/Other.dll"):
            with self.subTest(name):
                self.write("Product.Native", {"native/libcodec.a": b"", name: b""})
                with self.assertRaisesRegex(ValueError, f"Product.Native.*{name}"):
                    self.create()

    def test_a_part_no_package_holds_fails(self) -> None:
        self.write("Product.Native", {"README.md": b""})
        with self.assertRaisesRegex(ValueError, "No package holds these parts: codec, collector"):
            self.create()

    def test_a_missing_pin_fails(self) -> None:
        for pins in ({"codec": {}}, {"codec": "1"}, {"codec": {"version": 1}}):
            with self.subTest(pins):
                (self.root / "pins.json").write_text(json.dumps(pins), encoding="utf-8")
                with self.assertRaisesRegex(ValueError, "pins.json does not pin a version of codec"):
                    self.create()
        (self.root / "pins.json").write_text(json.dumps({"codec": {"version": "1"}}), encoding="utf-8")
        (self.root / "collector.txt").write_text("none", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "collector.txt does not pin a version of collector"):
            self.create()

    def test_npm_files_without_a_named_package_fail(self) -> None:
        self.write("Product.Tools", {"tools/node_modules/plain/index.js": b""})
        with self.assertRaisesRegex(ValueError, "hold no npm package"):
            self.create()
        self.write("Product.Tools", {"tools/node_modules/plain/package.json": json.dumps({"name": "plain"})})
        with self.assertRaisesRegex(ValueError, "names no package and version"):
            self.create()

    def run_main(self, created: str = CREATED) -> tuple[int, str]:
        (self.root / "manifest.json").write_text(json.dumps(self.manifest), encoding="utf-8")
        (self.root / "rules.json").write_text(json.dumps(self.rules), encoding="utf-8")
        arguments = ["sbom", "--manifest", self.root / "manifest.json", "--packages", self.root, "--source-root", self.root,
                     "--rules", self.root / "rules.json", "--created", created, "--output", self.root / "sbom.json"]
        errors = io.StringIO()
        with mock.patch.object(sys, "argv", [str(argument) for argument in arguments]), contextlib.redirect_stderr(errors):
            return MODULE.main(), errors.getvalue()

    def test_the_command_writes_the_document_or_says_why_not(self) -> None:
        self.assertEqual((0, ""), self.run_main())
        self.assertEqual(self.create(), json.loads((self.root / "sbom.json").read_text(encoding="utf-8")))
        with self.assertRaises(SystemExit), contextlib.redirect_stderr(io.StringIO()):
            self.run_main("yesterday")
        (self.root / "sbom.json").unlink()
        (self.root / "Product.Tools.9.0.0.nupkg").unlink()
        code, error = self.run_main()
        self.assertEqual(1, code)
        self.assertIn("Product.Tools.9.0.0.nupkg", error)
        self.assertFalse((self.root / "sbom.json").exists())


class ReleaseSbomRulesTests(unittest.TestCase):
    def setUp(self) -> None:
        self.rules = json.loads((ROOT / "eng" / "release-sbom-rules.json").read_text(encoding="utf-8"))

    def test_every_part_has_a_pinned_version_and_a_rule(self) -> None:
        for key, component in self.rules["components"].items():
            with self.subTest(key):
                self.assertRegex(MODULE.pinned_version(ROOT, key, component["version"]), r"\A[0-9a-f][\w.~+-]*\Z")
                self.assertIn("{version}", component["purl"])
        named = {part for rule in self.rules["files"] for part in rule["components"]}
        self.assertEqual(set(self.rules["components"]), named)

    def test_every_rule_names_released_packages(self) -> None:
        packages = json.loads((ROOT / "eng" / "release-manifest.json").read_text(encoding="utf-8"))["packages"]
        for rule in self.rules["files"]:
            for pattern in rule["packages"]:
                self.assertTrue(any(MODULE.fnmatch.fnmatchcase(package, pattern) for package in packages), pattern)


if __name__ == "__main__":
    unittest.main()

# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import importlib.util
from pathlib import Path
import sys
import tempfile
import unittest


SCRIPT = Path(__file__).resolve().parents[1] / "classify-ci-impact.py"
SPEC = importlib.util.spec_from_file_location("classify_ci_impact", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
IMPACT = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = IMPACT
SPEC.loader.exec_module(IMPACT)


class CiImpactTests(unittest.TestCase):
    def test_markdown_add_edit_and_delete_are_documentation_only(self):
        changes = [
            IMPACT.Change("README.md", b"old", b"new"),
            IMPACT.Change("docs/new.md", None, b"new"),
            IMPACT.Change("docs/old.md", b"old", None),
        ]

        self.assertEqual("docs", IMPACT.classify(changes))

    def test_documentation_images_are_documentation_only(self):
        changes = [
            IMPACT.Change("docs/images/chart-new.svg", None, b"<svg/>"),
            IMPACT.Change("docs/images/chart-old.svg", b"<svg/>", None),
            IMPACT.Change("docs/images/photo.PNG", b"old", b"new"),
            IMPACT.Change("README.md", b"old", b"new"),
        ]

        self.assertEqual("docs", IMPACT.classify(changes))

    def test_images_outside_documentation_are_full(self):
        for path in ("src/NetWasm.Templates/icon.png", "eng/images/chart.svg", "docs-site/logo.svg"):
            with self.subTest(path=path):
                self.assertEqual("full", IMPACT.classify([IMPACT.Change(path, b"old", b"new")]))

    def test_package_description_only_is_documentation(self):
        before = b"<Project><PropertyGroup><Version>1</Version><Description>Before</Description></PropertyGroup></Project>"
        after = b"<Project><PropertyGroup><Version>1</Version><Description>After</Description></PropertyGroup></Project>"

        self.assertEqual(
            "docs",
            IMPACT.classify([IMPACT.Change("src/Example/Example.csproj", before, after)]),
        )

    def test_project_semantics_cannot_hide_behind_description_change(self):
        before = b"<Project><PropertyGroup><Version>1</Version><Description>Before</Description></PropertyGroup></Project>"
        after = b"<Project><PropertyGroup><Version>2</Version><Description>After</Description></PropertyGroup></Project>"

        self.assertEqual(
            "full",
            IMPACT.classify([IMPACT.Change("src/Example/Example.csproj", before, after)]),
        )

    def test_ci_infrastructure_and_docs_use_ci_scope(self):
        changes = [
            IMPACT.Change(".github/workflows/ci.yml", b"old", b"new"),
            IMPACT.Change("eng/classify-ci-impact.py", b"old", b"new"),
            IMPACT.Change("eng/compiler-test-durations.json", b"{}", b'{"schemaVersion": 1}'),
            IMPACT.Change(".github/workflows/compiler-tests.yml", b"old", b"new"),
            IMPACT.Change(".github/workflows/validation.yml", b"old", b"new"),
            IMPACT.Change(".github/workflows/coverage.yml", b"old", b"new"),
            IMPACT.Change("eng/compiler-test-full-durations.json", b"{}", b'{"schemaVersion": 1}'),
            IMPACT.Change("docs/maintenance.md", b"old", b"new"),
        ]

        self.assertEqual("ci", IMPACT.classify(changes))

    def test_reviewed_release_infrastructure_uses_ci_scope(self):
        changes = [
            IMPACT.Change(".github/workflows/release.yml", b"old", b"new"),
            IMPACT.Change("eng/release-train.py", b"old", b"new"),
            IMPACT.Change("eng/publish-release-packages.py", b"old", b"new"),
            IMPACT.Change("eng/tests/test_release_train.py", b"old", b"new"),
        ]

        self.assertEqual("ci", IMPACT.classify(changes))

    def test_code_unknown_ci_file_add_delete_and_symlink_changes_are_full(self):
        changes = [
            IMPACT.Change("src/Compiler.cs", b"old", b"new"),
            IMPACT.Change("eng/unreviewed-ci-helper.py", b"old", b"new"),
            IMPACT.Change("eng/verify-ci-results.py", None, b"new"),
            IMPACT.Change("eng/verify-ci-results.py", b"old", None),
            IMPACT.Change("src/Broken.csproj", b"not xml", b"still not xml"),
            IMPACT.Change(
                "eng/classify-ci-impact.py",
                b"old",
                b"target",
                current_mode="120000",
            ),
        ]

        for change in changes:
            with self.subTest(path=change.path):
                self.assertEqual("full", IMPACT.classify([change]))

    def test_ci_infrastructure_mixed_with_product_code_is_full(self):
        self.assertEqual("full", IMPACT.classify([
            IMPACT.Change("eng/classify-ci-impact.py", b"old", b"new"),
            IMPACT.Change("src/Compiler.cs", b"old", b"new"),
        ]))

    def test_empty_change_set_fails_closed(self):
        self.assertEqual("full", IMPACT.classify([]))

    def test_changed_markdown_links_must_resolve(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "docs").mkdir()
            (root / "docs/index.md").write_text("[Good](page.md)\n")
            (root / "docs/page.md").write_text("ok\n")
            change = IMPACT.Change(
                "docs/index.md",
                b"old",
                (root / "docs/index.md").read_bytes(),
            )
            IMPACT.verify_changed_markdown_links(root, [change])
            broken = IMPACT.Change("docs/index.md", b"old", b"[Bad](missing.md)\n")
            with self.assertRaisesRegex(ValueError, "broken local Markdown link"):
                IMPACT.verify_changed_markdown_links(root, [broken])
            (root / "docs/images").mkdir()
            (root / "docs/images/chart.svg").write_text("<svg/>")
            shown = IMPACT.Change("docs/index.md", b"old", b"![A chart](images/chart.svg)\n")
            IMPACT.verify_changed_markdown_links(root, [shown])
            broken = IMPACT.Change("docs/index.md", b"old", b"![A chart](images/renamed.svg)\n")
            with self.assertRaisesRegex(ValueError, "broken local Markdown link"):
                IMPACT.verify_changed_markdown_links(root, [broken])


if __name__ == "__main__":
    unittest.main()

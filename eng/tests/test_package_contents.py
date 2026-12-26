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
import warnings
import zipfile


SCRIPT = Path(__file__).resolve().parents[1] / "package-contents.py"
SPEC = importlib.util.spec_from_file_location("package_contents", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)


def nuspec(package_id: str = "Example", version: str = "1.0.0") -> str:
    return (f'<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"><metadata><id>{package_id}</id>'
            f"<version>{version}</version></metadata></package>")


class PackageContentsTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.files = [("Example.nuspec", nuspec()), ("lib/a.dll", "a"), ("lib/b.dll", "b")]
        self.contents = self.root / "contents.json"
        self.assertEqual((0, "", ""), self.run_main("write", "--output", self.contents, self.package("built", self.files)))

    def package(self, name: str, files: list[tuple[str, str]], compression: int = zipfile.ZIP_STORED) -> Path:
        path = self.root / f"{name}.nupkg"
        with warnings.catch_warnings(), zipfile.ZipFile(path, "w", compression) as archive:
            warnings.simplefilter("ignore")
            for entry, content in files:
                archive.writestr(entry, content)
        return path

    def run_main(self, *arguments: object) -> tuple[int, str, str]:
        output, errors = io.StringIO(), io.StringIO()
        with mock.patch.object(sys, "argv", ["package-contents", *map(str, arguments)]), \
                contextlib.redirect_stdout(output), contextlib.redirect_stderr(errors):
            return MODULE.main(), output.getvalue(), errors.getvalue()

    def check(self, files: list[tuple[str, str]], compression: int = zipfile.ZIP_STORED) -> tuple[int, str]:
        code, output, errors = self.run_main("check", "--contents", self.contents, self.package("got", files, compression))
        self.assertEqual("", errors)
        return code, output

    def test_a_signed_and_recompressed_package_matches(self) -> None:
        signed = [*reversed(self.files), (".signature.p7s", "signature")]

        self.assertEqual((0, "got.nupkg: matches\n"), self.check(signed, zipfile.ZIP_DEFLATED))

    def test_names_every_difference(self) -> None:
        changed = [("Example.nuspec", nuspec()), ("lib/b.dll", "B"), ("lib/c.dll", "c"), ("lib/.signature.p7s", "x")]

        self.assertEqual(
            (1, "got.nupkg: does not match\n  missing: lib/a.dll\n  added: lib/.signature.p7s\n  added: lib/c.dll\n"
                "  changed: lib/b.dll\n"),
            self.check(changed))

    def test_a_file_held_twice_never_matches(self) -> None:
        for duplicate in ("lib/a.dll", ".signature.p7s"):
            with self.subTest(duplicate):
                code, output = self.check([*self.files, (".signature.p7s", "s"), (duplicate, "a")])
                self.assertEqual(1, code)
                self.assertIn(f"it holds {duplicate} twice", output)

    def test_an_unlisted_version_does_not_match(self) -> None:
        code, output = self.check([("Example.nuspec", nuspec(version="1.0.1")), *self.files[1:]])

        self.assertEqual((1, "got.nupkg: does not match\n  Example 1.0.1 is not in the list\n"), (code, output))

    def test_a_package_that_cannot_be_read_does_not_match(self) -> None:
        cases = {
            "exactly one nuspec": self.files[1:],
            "names no package and version": [("Example.nuspec", nuspec(package_id=""))],
            "mismatched tag": [("Example.nuspec", "<package></metadata>")],
        }
        for expected, files in cases.items():
            with self.subTest(expected):
                code, output = self.check(files)
                self.assertEqual(1, code)
                self.assertIn(expected, output)
        broken = self.root / "broken.nupkg"
        broken.write_bytes(b"no archive")
        code, output, _ = self.run_main("check", "--contents", self.contents, broken, self.package("good", self.files))
        self.assertEqual(1, code)
        self.assertIn("broken.nupkg: does not match", output)
        self.assertIn("good.nupkg: matches", output)

    def test_does_not_read_a_list_of_another_schema(self) -> None:
        self.contents.write_text(json.dumps({"schemaVersion": 2, "packages": {}}), encoding="utf-8")

        code, output, errors = self.run_main("check", "--contents", self.contents, self.root / "built.nupkg")

        self.assertEqual((1, ""), (code, output))
        self.assertIn("schema", errors)

    def test_writes_no_list_of_unreadable_or_repeated_packages(self) -> None:
        output = self.root / "other.json"
        built = self.root / "built.nupkg"
        for packages, expected in (([built, built], "Example 1.0.0 is given twice"),
                                   ([self.root / "absent.nupkg"], "absent.nupkg")):
            with self.subTest(expected):
                code, _, errors = self.run_main("write", "--output", output, *packages)
                self.assertEqual(1, code)
                self.assertIn(expected, errors)
                self.assertFalse(output.exists())
        with self.assertRaisesRegex(ValueError, "no packages"):
            MODULE.list_packages([])


if __name__ == "__main__":
    unittest.main()

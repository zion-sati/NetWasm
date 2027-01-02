# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

import contextlib
import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import tempfile
import unittest
from unittest import mock


ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("check_shipped_source", ROOT / "eng" / "check-shipped-source.py")
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)
BASE = "dotnet/runtime", MODULE.BASE[1], ""
SHIPPED = "dotnet/dotnet", "v11.0.101", "src/runtime/"
READER = "src/libraries/Lib/src/Reader.cs"
OLD = "class Reader\n{\n    int Read() => 1;\n    int Peek() => 2;\n}\n"
NEW = "class Reader\n{\n    int Read() => Checked(1);\n    int Peek() => 2;\n}\n"


def blob(text: str) -> str:
    return hashlib.sha1(text.encode()).hexdigest()


class Repositories:
    """Both repositories' files, answering GitHub's tree listings and raw file requests."""

    def __init__(self, before: dict[str, str], after: dict[str, str]) -> None:
        self.sides = {BASE: before, SHIPPED: after}
        self.requests: list[str] = []
        self.truncated = False

    def __call__(self, url: str) -> bytes:
        self.requests.append(url)
        if url == MODULE.RELEASES:
            return json.dumps({"latest-sdk": "11.0.101"}).encode()
        for (repository, revision, prefix), files in self.sides.items():
            raw = f"{MODULE.RAW}{repository}/{revision}/{prefix}"
            if url.startswith(raw):
                return files[url.removeprefix(raw)].encode()
            listing = f"{MODULE.API}{repository}/git/trees/{revision}:{prefix}"
            if url.startswith(listing):
                return self.listed(files, url.removeprefix(listing))
        raise AssertionError(f"Unexpected request: {url}")

    def listed(self, files: dict[str, str], request: str) -> bytes:
        folder = request.removesuffix("?recursive=1") + "/"
        inside = {path.removeprefix(folder): text for path, text in files.items() if path.startswith(folder)}
        items = {}
        for path, text in inside.items():
            name, _, rest = path.partition("/")
            if rest:
                items[name] = {"path": name, "type": "tree", "sha": blob(json.dumps(sorted(
                    (other, value) for other, value in inside.items() if other.startswith(name + "/"))))}
            if not rest or request.endswith("?recursive=1"):
                items[path] = {"path": path, "type": "blob", "sha": blob(text)}
        return json.dumps({"truncated": self.truncated, "tree": list(items.values())}).encode()


class CheckShippedSourceTests(unittest.TestCase):
    def run_check(self, ours: dict[str, str], before: dict[str, str], after: dict[str, str],
                  accepted: dict[str, object] | None = None, arguments: list[str] | None = None) -> tuple[int, list[str]]:
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            for path, text in (ours | {"eng/shipped-source-accepted.json": json.dumps(accepted or {})}).items():
                (root / path).parent.mkdir(parents=True, exist_ok=True)
                (root / path).write_text(text, encoding="utf-8")
            self.repositories = Repositories(before, after)
            output = io.StringIO()
            with mock.patch.object(MODULE, "ROOTS", ["src/libraries"]), contextlib.redirect_stdout(output):
                code = MODULE.main(["--source-root", folder, *(arguments or [])], self.repositories)
        return code, output.getvalue().splitlines()

    def test_a_copy_of_the_old_file_is_reported(self) -> None:
        code, lines = self.run_check({"src/libraries/Lib/Reader.cs": OLD}, {READER: OLD}, {READER: NEW})
        self.assertEqual(1, code)
        self.assertEqual([f"src/libraries/Lib/Reader.cs: lacks 1 of 1 new lines, keeps 1 of 1 removed ones of {READER}",
                          "1 to look at. .NET SDK 11.0.101 ships 1 source files that differ from the ports' base."], lines)

    def test_a_line_only_removed_upstream_is_reported(self) -> None:
        after = OLD.replace("    int Peek() => 2;\n", "")
        code, lines = self.run_check({"src/libraries/Lib/Reader.cs": OLD}, {READER: OLD}, {READER: after})
        self.assertEqual((1, True), (code, "lacks 0 of 0 new lines, keeps 1 of 1 removed ones" in lines[0]))

    def test_a_copy_with_the_change_passes_whatever_its_comments_and_spacing(self) -> None:
        ours = "// NetWasm: a note.\n" + NEW.replace("    ", "\t").replace("1);", "1); // why")
        self.assertEqual(0, self.run_check({"src/libraries/Lib/Reader.cs": ours}, {READER: OLD}, {READER: NEW})[0])

    def test_only_a_resembling_file_is_a_copy(self) -> None:
        ours = {"src/libraries/Other/Reader.cs": "class Other\n{\n    long Position;\n    long Length;\n}\n",
                "src/libraries/Lib/obj/Reader.cs": OLD, "src/libraries/Lib/Writer.cs": OLD}
        self.assertEqual(0, self.run_check(ours, {READER: OLD}, {READER: NEW})[0])

    def test_a_file_new_in_the_release_is_compared(self) -> None:
        after = {READER: NEW, "src/libraries/New/src/Reader.cs": NEW}
        code, lines = self.run_check({"src/libraries/Lib/Reader.cs": OLD}, {READER: NEW}, after)
        self.assertEqual((1, True), (code, lines[0].endswith("removed ones of src/libraries/New/src/Reader.cs")))

    def test_tests_and_other_files_are_not_compared(self) -> None:
        before = {"src/libraries/Lib/tests/Reader.cs": OLD, "src/libraries/Lib/src/Lib.csproj": "a", "src/libraries/Reader.cs": OLD}
        after = {"src/libraries/Lib/tests/Reader.cs": NEW, "src/libraries/Lib/src/Lib.csproj": "b", "src/libraries/Reader.cs": NEW,
                 "src/libraries/notes.md": "c"}
        code, lines = self.run_check({"src/libraries/Lib/Reader.cs": OLD}, before, after)
        self.assertEqual((1, 2), (code, len(lines)))
        self.assertTrue(lines[0].endswith("of src/libraries/Reader.cs"))

    def test_a_difference_is_accepted_for_one_shipped_version(self) -> None:
        accepted = {"src/libraries/Lib/Reader.cs": {"shipped": blob(NEW), "reason": "no such file on WASI"}}
        ours = {"src/libraries/Lib/Reader.cs": OLD}
        self.assertEqual(0, self.run_check(ours, {READER: OLD}, {READER: NEW}, accepted)[0])
        code, lines = self.run_check(ours, {READER: OLD}, {READER: NEW + "// later\n"}, accepted)
        self.assertEqual((1, 3), (code, len(lines)))
        self.assertIn("remove or review it", lines[1])

    def test_the_sdk_can_be_named(self) -> None:
        self.run_check({}, {READER: OLD}, {READER: OLD}, arguments=["--sdk", "11.0.101"])
        self.assertNotIn(MODULE.RELEASES, self.repositories.requests)
        self.assertEqual(2, len(self.repositories.requests))

    def test_a_listing_cut_short_stops_the_run(self) -> None:
        repositories = Repositories({READER: OLD}, {READER: NEW})
        repositories.truncated = True
        with self.assertRaisesRegex(ValueError, "cut the listing of src/libraries short"):
            MODULE.changed_files(SHIPPED, ["src/libraries"], repositories)

    def test_the_token_goes_to_the_api_only(self) -> None:
        with mock.patch.dict(os.environ, {"GITHUB_TOKEN": "secret"}), mock.patch.object(MODULE.urllib.request, "urlopen") as opened:
            MODULE.fetch(MODULE.API + "x")
            MODULE.fetch(MODULE.RAW + "x")
        self.assertEqual(["Bearer secret", None], [call.args[0].get_header("Authorization") for call in opened.call_args_list])

    def test_the_accepted_differences_name_files_and_reasons(self) -> None:
        for path, entry in json.loads((ROOT / "eng/shipped-source-accepted.json").read_text(encoding="utf-8")).items():
            self.assertTrue((ROOT / path).is_file(), path)
            self.assertRegex(entry["shipped"], "^[0-9a-f]{40}$")
            self.assertTrue(entry["reason"])


if __name__ == "__main__":
    unittest.main()

# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

from __future__ import annotations

from contextlib import redirect_stdout
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import urllib.error
import urllib.request


SCRIPT = Path(__file__).parents[1] / "fetch-moved-host-inputs.py"
SPEC = importlib.util.spec_from_file_location("fetch_moved_host_inputs", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)

LIBRARY = b"library bytes"
SOURCE = b"source bytes"
LIBRARY_DIGEST = hashlib.sha256(LIBRARY).hexdigest()
SOURCE_DIGEST = hashlib.sha256(SOURCE).hexdigest()
OLD = "https://old.example/pool"
NEW = "https://new.example/files"


class Response(io.BytesIO):
    def __enter__(self) -> "Response":
        return self

    def __exit__(self, *_: object) -> None:
        self.close()


class Host:
    """Answers HEAD and GET like a web server holding `files`; `gone` answers 404, `unreachable` no answer."""

    def __init__(self, files: dict[str, bytes], gone: frozenset[str] = frozenset(),
                 unreachable: frozenset[str] = frozenset(), status: int = 404) -> None:
        self.files = files
        self.gone = gone
        self.unreachable = unreachable
        self.status = status
        self.requests: list[tuple[str, str]] = []

    def __call__(self, request: object, timeout: float) -> Response:
        url = request.full_url
        self.requests.append((request.get_method(), url))
        if url in self.unreachable:
            raise urllib.error.URLError("no route to host")
        if url in self.gone:
            raise urllib.error.HTTPError(url, self.status, "gone", None, None)
        return Response(self.files.get(url, b""))


def toolchain(root: Path, library_url: str, source_url: str, rid: str = "linux-x64") -> Path:
    (root / "eng").mkdir(parents=True)
    (root / "eng" / "toolchain.json").write_text(json.dumps({
        "hostArtifacts": {
            "gccLibatomicSource": {
                "version": "14.2.0",
                "descriptorUrl": source_url,
                "descriptorSha256": SOURCE_DIGEST,
            },
            "hosts": {
                rid: {"libatomic": {"url": library_url, "sha256": LIBRARY_DIGEST}},
                "win-x64": {"node": {"url": f"{OLD}/node.zip", "sha256": "0" * 64}},
            },
        },
    }), encoding="utf-8")
    return root


class FetchMovedHostInputsTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.source = toolchain(self.root / "source", f"{OLD}/libatomic.deb", f"{OLD}/gcc.dsc")
        self.current = toolchain(self.root / "current", f"{NEW}/libatomic.deb", f"{NEW}/gcc.dsc")
        self.cache = self.root / "cache"

    def fetch(self, host: Host, rid: str = "linux-x64") -> list[str]:
        return MODULE.fetch(self.source, self.current, rid, self.cache, host)

    def test_pins_reads_both_shapes_and_skips_a_location_without_its_digest(self) -> None:
        node = {"url": "a", "sha256": "1", "nested": [{"descriptorUrl": "b", "descriptorSha256": "2"}],
                "patchUrl": "c", "other": 3}
        self.assertEqual(list(MODULE.pins(node)), [("a", "1"), ("b", "2")])

    def test_host_pins_reads_the_shared_pins_and_only_the_hosts_own(self) -> None:
        self.assertEqual(MODULE.host_pins(self.source, "linux-x64"),
                         [(f"{OLD}/gcc.dsc", SOURCE_DIGEST), (f"{OLD}/libatomic.deb", LIBRARY_DIGEST)])
        self.assertEqual(MODULE.host_pins(self.source, "osx-arm64"), [(f"{OLD}/gcc.dsc", SOURCE_DIGEST)])

    def test_a_gone_input_is_fetched_from_where_the_current_toolchain_pins_its_digest(self) -> None:
        host = Host({f"{NEW}/libatomic.deb": LIBRARY, f"{NEW}/gcc.dsc": SOURCE},
                    gone=frozenset({f"{OLD}/libatomic.deb", f"{OLD}/gcc.dsc"}))

        self.assertEqual(self.fetch(host), ["gcc.dsc", "libatomic.deb"])

        self.assertEqual((self.cache / f"{SOURCE_DIGEST[:16]}-gcc.dsc").read_bytes(), SOURCE)
        self.assertEqual((self.cache / f"{LIBRARY_DIGEST[:16]}-libatomic.deb").read_bytes(), LIBRARY)

    def test_a_410_counts_as_gone(self) -> None:
        host = Host({f"{NEW}/libatomic.deb": LIBRARY}, gone=frozenset({f"{OLD}/libatomic.deb"}), status=410)

        self.assertEqual(self.fetch(host), ["libatomic.deb"])

    def test_an_input_still_at_its_pinned_location_is_left_to_the_tags_build(self) -> None:
        host = Host({}, gone=frozenset({f"{OLD}/gcc.dsc"}))
        host.files[f"{NEW}/gcc.dsc"] = SOURCE

        self.assertEqual(self.fetch(host), ["gcc.dsc"])
        self.assertNotIn(("GET", f"{NEW}/libatomic.deb"), host.requests)
        self.assertFalse((self.cache / f"{LIBRARY_DIGEST[:16]}-libatomic.deb").exists())

    def test_any_other_error_answer_is_left_to_the_tags_build(self) -> None:
        host = Host({}, gone=frozenset({f"{OLD}/libatomic.deb", f"{OLD}/gcc.dsc"}), status=503)

        self.assertEqual(self.fetch(host), [])
        self.assertEqual([method for method, _ in host.requests], ["HEAD", "HEAD"])

    def test_no_answer_stops_with_the_location(self) -> None:
        host = Host({}, unreachable=frozenset({f"{OLD}/gcc.dsc"}))

        with self.assertRaises(SystemExit) as stop:
            self.fetch(host)

        self.assertIn(f"Cannot reach {OLD}/gcc.dsc", str(stop.exception))

    def test_an_input_the_current_toolchain_pins_at_the_same_location_is_not_asked_about(self) -> None:
        current = toolchain(self.root / "same", f"{OLD}/libatomic.deb", f"{OLD}/gcc.dsc")
        host = Host({})

        self.assertEqual(MODULE.fetch(self.source, current, "linux-x64", self.cache, host), [])
        self.assertEqual(host.requests, [])

    def test_a_digest_the_current_toolchain_no_longer_pins_is_left_to_the_tags_build(self) -> None:
        current = self.root / "unpinned"
        (current / "eng").mkdir(parents=True)
        (current / "eng" / "toolchain.json").write_text(json.dumps({"hostArtifacts": {"hosts": {}}}),
                                                        encoding="utf-8")
        host = Host({})

        self.assertEqual(MODULE.fetch(self.source, current, "linux-x64", self.cache, host), [])
        self.assertEqual(host.requests, [])

    def test_other_bytes_at_the_new_location_stop_without_writing(self) -> None:
        host = Host({f"{NEW}/gcc.dsc": b"other bytes"}, gone=frozenset({f"{OLD}/gcc.dsc"}))

        with self.assertRaises(SystemExit) as stop:
            self.fetch(host, rid="osx-arm64")

        self.assertIn(f"{NEW}/gcc.dsc does not hold the bytes {OLD}/gcc.dsc pins", str(stop.exception))
        self.assertEqual(list(self.cache.iterdir()), [])

    def test_the_cache_name_is_the_tags_own(self) -> None:
        self.assertEqual(MODULE.cache_name(f"{OLD}/dir/libatomic1_14.deb?x=1", LIBRARY_DIGEST),
                         f"{LIBRARY_DIGEST[:16]}-libatomic1_14.deb")

    def test_main_prints_each_fetched_file(self) -> None:
        original = MODULE.open_url
        MODULE.open_url = Host({f"{NEW}/gcc.dsc": SOURCE}, gone=frozenset({f"{OLD}/gcc.dsc"}))
        self.addCleanup(setattr, MODULE, "open_url", original)
        output = io.StringIO()
        with redirect_stdout(output):
            result = MODULE.main(["--rid", "osx-arm64", "--source", str(self.source),
                                  "--current", str(self.current), "--cache", str(self.cache)])

        self.assertEqual(result, 0)
        self.assertEqual(output.getvalue(), "Fetched gcc.dsc\n")


    def test_open_url_reads_the_location(self) -> None:
        stored = self.root / "stored.bin"
        stored.write_bytes(SOURCE)

        with MODULE.open_url(urllib.request.Request(stored.as_uri()), 5) as response:
            self.assertEqual(response.read(), SOURCE)

    def test_the_script_runs_as_a_command(self) -> None:
        same = toolchain(self.root / "same", f"{OLD}/libatomic.deb", f"{OLD}/gcc.dsc")

        result = subprocess.run([sys.executable, "-B", str(SCRIPT), "--rid", "linux-x64", "--source", str(self.source),
                                 "--current", str(same), "--cache", str(self.cache)],
                                capture_output=True, text=True, check=False)

        self.assertEqual((result.returncode, result.stdout, result.stderr), (0, "", ""))
        self.assertTrue(self.cache.is_dir())


if __name__ == "__main__":
    unittest.main()

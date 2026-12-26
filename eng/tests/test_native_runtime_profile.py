# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Maintainer native-profile validation, before toolchain or dependency work."""

from __future__ import annotations

import json
import subprocess
import tempfile
import unittest
from pathlib import Path
from types import MappingProxyType


SCRIPT = Path(__file__).parents[1] / "build-netwasm-runtime.sh"


class NativeRuntimeProfileTests(unittest.TestCase):
    def test_rejects_unknown_profile_before_creating_output(self) -> None:
        self.assert_rejected("release", "fast", "native profile must be")

    def test_rejects_speed_in_debug_before_creating_output(self) -> None:
        self.assert_rejected("debug", "speed", "speed native profile requires release")

    def test_rejects_callbacks_whose_object_the_layout_does_not_name(self) -> None:
        for support in (None, {}, {"fileName": "../x.o", "temporaryRuntimeExports": []},
                        {"fileName": "x.o"}, {"fileName": "x.o", "temporaryRuntimeExports": ["a b"]}):
            with self.subTest(support=support):
                self.assert_layout_rejected(support, 1, "must name its callback object")

    def test_rejects_callbacks_without_their_object(self) -> None:
        self.assert_layout_rejected(
            {"fileName": "x.o", "temporaryRuntimeExports": ["getter"]}, 2, "missing native callback object")

    def assert_layout_rejected(self, support: object, code: int, expected: str) -> None:
        layout = {"schemaVersion": 4, "target": "wasm32", "applicationStaticDataEnd": 1 << 24, "runtimeFeatures": [],
                  "importModules": [], "nativeImports": [], "nativeCallbackSupport": support}
        self.assert_rejected("debug", "size", expected, code=code, layout=layout)

    def assert_rejected(self, configuration: str, profile: str, expected: str, *, code: int = 2,
                        layout: object = MappingProxyType({})) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            layout_path = root / "layout.json"
            layout_path.write_text(json.dumps(dict(layout)), encoding="utf-8")
            output = root / "runtime.a"
            result = subprocess.run(
                ["bash", str(SCRIPT), "--runtime-layout", str(layout_path), "--output", str(output),
                 "--configuration", configuration, "--native-profile", profile],
                check=False, capture_output=True, text=True,
            )
            self.assertEqual(code, result.returncode)
            self.assertIn(expected, result.stderr)
            self.assertFalse(output.exists())


if __name__ == "__main__":
    unittest.main()

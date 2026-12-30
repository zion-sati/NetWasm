# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

import contextlib
import importlib.util
import io
import json
from pathlib import Path
import tempfile
import threading
import time
from types import SimpleNamespace
import unittest
from unittest import mock


SCRIPT = Path(__file__).resolve().parents[2] / "tests/end-to-end/browser-interop/browser_qualification.py"


def load():
    spec = importlib.util.spec_from_file_location("browser_qualification", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class Tools:
    """Stands in for dotnet and Node.js, and counts what runs at once."""

    def __init__(self, module, broken=None):
        self.digest, self.broken = module.digest, broken
        self.lock, self.running, self.most, self.published = threading.Lock(), {}, {}, []

    def run(self, command, *, cwd, stdout, **_):
        cell = Path(cwd)
        stage = "app" if command[0] == "node" else command[1]
        with self.lock:
            self.running[stage] = self.running.get(stage, 0) + 1
            self.most[stage] = max(self.most.get(stage, 0), self.running[stage])
            if stage == "publish":
                self.published.append(cell.name)
        time.sleep(0.05)
        code = 0
        if stage == "publish":
            published = cell / "bin" / command[command.index("-c") + 1] / "net" / "publish"
            published.mkdir(parents=True)
            (published / "app.wasm").write_text(cell.name)
            code = int(cell.name == self.broken)
        elif stage == "msbuild":
            runtime = cell / "bin/runtime"
            runtime.write_text("runtime")
            stdout.write(json.dumps({"Items": {"NetWasmComponentRuntime": [{
                "WasmTarget": "wasm32", "GarbageCollector": "Compact", "Identity": str(runtime),
                "Digest": self.digest(runtime)}]}}))
        elif stage == "app":
            Path(command[4]).write_text(json.dumps({"passed": True, "cell": cell.name}))
        with self.lock:
            self.running[stage] -= 1
        return SimpleNamespace(returncode=code)


class BrowserQualificationTests(unittest.TestCase):
    KINDS = ["command", "worker", "page", "timezone"]
    CELLS = [f"{kind}-{profile}" for kind in KINDS for profile in ("debug", "release")]

    def qualify(self, parallel, broken=None):
        module = load()
        tools = Tools(module, broken)
        summary, saved = {"cells": []}, []
        with tempfile.TemporaryDirectory() as directory, mock.patch.object(module.subprocess, "run", tools.run), \
                mock.patch.object(module, "variants", return_value=[(None, {})]), \
                mock.patch.object(module.shutil, "which", return_value="npm"), contextlib.redirect_stdout(io.StringIO()):
            arguments = dict(root=Path(directory), env={}, feed=Path(directory), version="1", sdk_version="10",
                             node="node", kinds=self.KINDS, profiles=["Debug", "Release"], collectors=[None],
                             summary=summary, save=lambda: saved.append(json.dumps(summary)), parallel=parallel)
            if broken is None:
                module.run_cells(**arguments)
            else:
                with self.assertRaisesRegex(AssertionError, "publish failed"):
                    module.run_cells(**arguments)
        return tools, summary, saved

    def names(self, summary):
        return [f"{row['kind']}-{row['profile'].lower()}" for row in summary["cells"]]

    def test_runs_one_cell_at_a_time_by_default_order(self):
        tools, summary, _ = self.qualify(1)
        self.assertEqual({1}, set(tools.most.values()))
        self.assertEqual(self.CELLS, tools.published)
        self.assertEqual(self.CELLS, self.names(summary))
        self.assertTrue(summary["passed"])

    def test_builds_side_by_side_and_runs_one_app_at_a_time(self):
        tools, summary, saved = self.qualify(3)
        self.assertGreater(tools.most["publish"], 1)
        self.assertLessEqual(tools.most["publish"], 3)
        self.assertEqual(1, tools.most["app"])
        self.assertEqual(self.CELLS, self.names(summary))
        self.assertEqual(self.CELLS, [row["browser"]["cell"] for row in summary["cells"]])
        self.assertTrue(summary["passed"])
        self.assertEqual(summary, json.loads(saved[-1]))

    def test_a_failed_cell_fails_the_run_and_stops_the_rest(self):
        for parallel in (1, 2):
            with self.subTest(parallel=parallel):
                tools, summary, saved = self.qualify(parallel, broken=self.CELLS[1])
                self.assertNotIn("passed", summary)
                self.assertNotIn(self.CELLS[-1], tools.published)
                self.assertEqual(1, summary["cells"][1]["stages"]["publish"])
                self.assertEqual(summary, json.loads(saved[-1]))


if __name__ == "__main__":
    unittest.main()

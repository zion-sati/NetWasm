# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""The library suites' runner, in a small repository of its own with a dotnet that only takes notes."""

import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest


ENG = Path(__file__).resolve().parents[1]
VERSION = "1.0.0-test"
# Notes each test run's start and end. The project named in BROKEN fails its Debug lane; the one in GONE loses the process
# that runs its lanes there.
DOTNET = """#!/usr/bin/env bash
case "$1" in restore) exit 0 ;; esac
case "$*" in *"-p:ArtifactsPath="*) ;; *) exit 9 ;; esac
for argument; do case "$argument" in *.csproj) project="$(basename "$argument" .csproj)" ;; esac; done
lane="$1"; case "$*" in *"--configuration Debug"*) lane=debug ;; esac
echo "+ $project $lane" >> "$NOTES"; sleep 0.4; echo "- $project $lane" >> "$NOTES"
if [ "$lane" = debug ] && [ "$project" = "${GONE:-}" ]; then
  # Up to the process the script itself started: some bash versions keep one between it and this one, some do not.
  parent() { ps -o ppid= -p "$1" | tr -d ' '; }
  lost="$PPID"
  while [ "$(parent "$(parent "$lost")")" != "$TESTER" ]; do lost="$(parent "$lost")"; [ "${lost:-0}" -gt 1 ] || exit 8; done
  kill -9 "$lost"
fi
if [ "$lane" = debug ] && [ "$project" = "${BROKEN:-}" ]; then echo "error CS0001: broken"; exit 4; fi
"""


class LibrarySuitesTests(unittest.TestCase):
    SUITES = ["A", "B", "C", "D"]

    def run_suites(self, *arguments: str, **environment: str):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source, tools, feed, logs = root / "source", root / "tools", root / "feed", root / "logs"
            for folder in (source / "eng", tools, feed):
                folder.mkdir(parents=True)
            for script in ("test-netwasm-app.sh", "side-by-side.sh"):
                shutil.copy(ENG / script, source / "eng" / script)
            (source / "eng/project-release-version.py").write_text("", encoding="utf-8")
            for name in self.SUITES:
                project = source / f"tests/libraries/{name}/{name}.csproj"
                project.parent.mkdir(parents=True)
                project.write_text('<Project Sdk="NetWasm.Sdk" />', encoding="utf-8")
            desktop = source / "tests/libraries/E/E.csproj"
            desktop.parent.mkdir()
            desktop.write_text('<Project Sdk="Microsoft.NET.Sdk" />', encoding="utf-8")
            git = ["git", "-C", str(source), "-c", "user.name=t", "-c", "user.email=t@example.invalid"]
            for command in (["init", "-q"], ["add", "-A"], ["commit", "-q", "-m", "suites"]):
                subprocess.run([*git, *command], check=True, capture_output=True)
            for package in ("NetWasm.Sdk", "NetWasm.App.Ref", "NetWasm.App.Runtime", "NetWasm.HostTools.linux-x64"):
                (feed / f"{package}.{VERSION}.nupkg").touch()
            dotnet = tools / "dotnet"
            dotnet.write_text(DOTNET, encoding="utf-8", newline="\n")
            dotnet.chmod(0o755)
            notes = root / "notes.txt"
            notes.touch()
            result = subprocess.run(
                [shutil.which("bash"), (source / "eng/test-netwasm-app.sh").as_posix(), feed.as_posix(), VERSION,
                 "--log-directory", logs.as_posix(), *arguments],
                capture_output=True, text=True, check=False, timeout=120,
                env={**os.environ, **environment, "NOTES": notes.as_posix(), "TESTER": str(os.getpid()),
                     "PATH": str(tools) + os.pathsep + os.environ["PATH"]})
            summary = logs / "summary.txt"
            return (result, notes.read_text(encoding="utf-8").splitlines(),
                    summary.read_text(encoding="utf-8").splitlines() if summary.exists() else None)

    def lanes(self) -> list[str]:
        return sorted([f"PASS {name} {lane}" for name in self.SUITES
                       for lane in ("desktop-net11.0", "net10.0-netwasm-Debug", "net10.0-netwasm-Release")]
                      + ["PASS E desktop-net11.0"])

    @staticmethod
    def most_at_once(notes: list[str]) -> int:
        running = most = 0
        for note in notes:
            running += 1 if note.startswith("+") else -1
            most = max(most, running)
        return most

    def test_runs_every_lane_once_whatever_runs_side_by_side(self):
        for arguments, most in (((), 1), (("--parallel", "3"), 3)):
            with self.subTest(arguments=arguments):
                result, notes, summary = self.run_suites(*arguments)
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual(self.lanes(), summary)
                told = [re.fullmatch(r"\[(\d+)/13\] (PASS .+) after \d+ s", line) for line in result.stdout.splitlines()]
                told = [line for line in told if line]
                self.assertEqual(self.lanes(), sorted(line.group(2) for line in told))
                numbers = [int(line.group(1)) for line in told]
                # Two that end together may both count the other.
                self.assertEqual(13, numbers[-1])
                if most == 1:
                    self.assertEqual(list(range(1, 14)), numbers)
                self.assertEqual(13, sum(note.startswith("+") for note in notes))
                self.assertEqual(most, self.most_at_once(notes))

    def test_one_projects_lanes_never_run_side_by_side(self):
        _, notes, _ = self.run_suites("--parallel", "4")
        for name in self.SUITES:
            self.assertEqual(1, self.most_at_once([note for note in notes if note.split()[1] == name]))

    def test_a_failed_lane_fails_the_run_and_the_others_still_run(self):
        result, _, summary = self.run_suites("--parallel", "3", BROKEN="B")
        self.assertEqual(1, result.returncode)
        self.assertIn("error CS0001: broken", result.stdout)
        self.assertEqual(13, len(summary))
        self.assertEqual(["FAIL B net10.0-netwasm-Debug"], [x.split(" (")[0] for x in summary if x.startswith("FAIL")])

    def test_a_project_that_ends_without_its_results_fails_the_run(self):
        result, _, summary = self.run_suites("--parallel", "3", GONE="C")
        self.assertEqual(1, result.returncode)
        self.assertIn("of 13 lanes ended with a result", result.stderr)
        self.assertNotIn("PASS C net10.0-netwasm-Release", summary)

    def test_a_shard_runs_its_own_projects_only(self):
        result, _, summary = self.run_suites("--shard", "2/2", "--parallel", "2")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual({"B", "D"}, {line.split()[1] for line in summary})

    def test_refuses_a_number_of_projects_that_is_none(self):
        result, notes, _ = self.run_suites("--parallel", "0")
        self.assertEqual(2, result.returncode)
        self.assertIn("usage:", result.stderr)
        self.assertEqual([], notes)


if __name__ == "__main__":
    unittest.main()

#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Start the process of the edits from a NetWasm.Compiler.Tasks package, as the development server starts it."""

from __future__ import annotations

import argparse
import json
import subprocess
import tempfile
import threading
import zipfile
from pathlib import Path

TASKS = "tasks/net10.0/"
# The process has no runtimeconfig.json of its own: it runs with that of the user's C# compiler.
FILES = {"NetWasm.FastEdits.dll", "Mono.Cecil.dll", "Mono.Cecil.Mdb.dll", "Mono.Cecil.Pdb.dll", "Mono.Cecil.Rocks.dll"}
# It begins with the build that it is told of. No build has left anything in the folder, and the process says so.
EXPECTED = ["Loading", "Build"]
SECONDS = 60


def compiler_configuration(dotnet: str) -> Path:
    version = subprocess.run([dotnet, "--version"], check=True, capture_output=True, text=True).stdout.strip()
    for line in subprocess.run([dotnet, "--list-sdks"], check=True, capture_output=True, text=True).stdout.splitlines():
        name, _, folder = line.partition(" ")
        if name == version:
            return Path(folder.strip("[]")) / version / "Roslyn" / "bincore" / "csc.runtimeconfig.json"
    raise ValueError(f"dotnet does not list its SDK {version}.")


def verify(package: Path, dotnet: str) -> None:
    with tempfile.TemporaryDirectory() as root, zipfile.ZipFile(package) as archive:
        names = [name for name in archive.namelist() if name.startswith(TASKS)]
        if missing := sorted(FILES - {name.removeprefix(TASKS) for name in names}):
            raise ValueError(f"{package.name} lacks {', '.join(missing)}.")
        archive.extractall(root, names)
        edits = Path(root) / "edits"
        edits.mkdir(mode=0o700)
        command = [dotnet, "exec", "--runtimeconfig", str(compiler_configuration(dotnet)), str(Path(root) / TASKS / "NetWasm.FastEdits.dll"), str(edits)]
        with subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True) as process:
            limit = threading.Timer(SECONDS, process.kill)
            limit.start()
            try:
                process.stdin.write("load\n")
                process.stdin.flush()
                answers = [process.stdout.readline() for _ in EXPECTED]
                # It ends with its input.
                process.stdin.close()
                code = process.wait()
            except BrokenPipeError:
                answers, code = [], process.wait()
            finally:
                limit.cancel()
        if code != 0 or [json.loads(answer).get("kind") for answer in answers if answer] != EXPECTED:
            raise ValueError(f"The process of the edits answered {''.join(answers)!r} and ended with {code}.")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", type=Path, required=True)
    parser.add_argument("--dotnet", default="dotnet")
    arguments = parser.parse_args()
    verify(arguments.package, arguments.dotnet)
    print(f"{arguments.package.name} starts the process of the edits.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

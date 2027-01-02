#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""List the SHA-256 of every file inside a release's packages, or check downloaded packages against such a list.

NuGet.org adds its signature to a package it receives, so the package a user downloads never has the hash of the one the
release built. The files inside do: the list covers them all, and a package matches only when it holds exactly those files
and, beside them, at most NuGet's own signature.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys
import zipfile
from pathlib import Path
from xml.etree import ElementTree


SIGNATURE = ".signature.p7s"


def package_identity(archive: zipfile.ZipFile) -> str:
    nuspecs = [name for name in archive.namelist() if "/" not in name and name.endswith(".nuspec")]
    if len(nuspecs) != 1:
        raise ValueError("it does not hold exactly one nuspec")
    root = ElementTree.fromstring(archive.read(nuspecs[0]))
    package_id, version = root.findtext("{*}metadata/{*}id"), root.findtext("{*}metadata/{*}version")
    if not package_id or not version:
        raise ValueError("its nuspec names no package and version")
    return f"{package_id} {version}"


def read_contents(path: Path) -> tuple[str, dict[str, str]]:
    """The package's identity and the SHA-256 of each of its files, NuGet's signature left out."""
    with zipfile.ZipFile(path) as archive:
        files: dict[str, str] = {}
        for entry in archive.infolist():
            # Readers differ on which of two entries with one name they take.
            if entry.filename in files:
                raise ValueError(f"it holds {entry.filename} twice")
            digest = hashlib.sha256()
            with archive.open(entry) as stream:
                for block in iter(lambda: stream.read(1024 * 1024), b""):
                    digest.update(block)
            files[entry.filename] = digest.hexdigest()
        files.pop(SIGNATURE, None)
        return package_identity(archive), files


def list_packages(paths: list[Path]) -> dict[str, dict[str, str]]:
    packages: dict[str, dict[str, str]] = {}
    for path in paths:
        identity, files = read_contents(path)
        if identity in packages:
            raise ValueError(f"{identity} is given twice")
        packages[identity] = files
    if not packages:
        raise ValueError("no packages are given")
    return dict(sorted(packages.items()))


def differences(packages: dict[str, dict[str, str]], path: Path) -> list[str]:
    identity, actual = read_contents(path)
    expected = packages.get(identity)
    if expected is None:
        return [f"{identity} is not in the list"]
    return (
        [f"missing: {name}" for name in sorted(expected.keys() - actual.keys())]
        + [f"added: {name}" for name in sorted(actual.keys() - expected.keys())]
        + [f"changed: {name}" for name in sorted(expected.keys() & actual.keys()) if expected[name] != actual[name]]
    )


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    write = commands.add_parser("write", help="write the list of the given packages")
    write.add_argument("--output", type=Path, required=True)
    check = commands.add_parser("check", help="check the given packages against a list")
    check.add_argument("--contents", type=Path, required=True)
    for command in (write, check):
        command.add_argument("packages", type=Path, nargs="+")
    arguments = parser.parse_args()

    if arguments.command == "write":
        try:
            packages = list_packages(arguments.packages)
        except (OSError, ValueError, zipfile.BadZipFile, ElementTree.ParseError) as error:
            print(f"The packages cannot be listed: {error}.", file=sys.stderr)
            return 1
        arguments.output.write_text(
            json.dumps({"schemaVersion": 1, "packages": packages}, indent=1, sort_keys=True) + "\n", encoding="utf-8")
        return 0

    contents = json.loads(arguments.contents.read_text(encoding="utf-8"))
    if contents.get("schemaVersion") != 1:
        print("The list has a schema this version cannot read.", file=sys.stderr)
        return 1
    failed = False
    for path in arguments.packages:
        try:
            found = differences(contents["packages"], path)
        except (OSError, ValueError, zipfile.BadZipFile, ElementTree.ParseError) as error:
            found = [str(error)]
        failed |= bool(found)
        print(f"{path.name}: {'does not match' if found else 'matches'}")
        for difference in found:
            print(f"  {difference}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())

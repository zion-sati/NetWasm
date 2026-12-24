#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Report the published security fixes the pinned third-party parts miss.

The parts are those of the release's bill of materials (eng/release-sbom-rules.json) and the npm packages the toolchain
package is staged from.
Four public sources are read: the OSV database for every part, the .NET and Node.js release lists, which flag security
releases, and the versions of the native libraries dotnet/runtime's latest release vendors, which move with a fix before
OSV lists it. eng/upstream-advisories.json holds the advisories that do not apply, each with the reason; one that no longer
matches a part has to be removed. Exit code 1 means a fix is missing; a source that cannot be read stops the run.
"""

from __future__ import annotations

import argparse
import importlib.util
import json
import re
import sys
import urllib.request
from collections.abc import Callable
from pathlib import Path


Fetch = Callable[[str, "bytes | None"], bytes]
OSV = "https://api.osv.dev/v1/querybatch"
OSV_BATCH = 1000
DOTNET = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/{channel}/releases.json"
NODE = "https://nodejs.org/dist/index.json"
VENDORED = "https://raw.githubusercontent.com/dotnet/runtime/v{version}/src/native/external/{library}-version.txt"
CLOSURES = ["eng/jco-transpile-closure.json", "eng/hosting-bundle-closure.json", "eng/binaryen-closure.json"]
# OSV holds no entries for these kinds of package address.
UNLISTED = ("pkg:deb/", "pkg:generic/")


def fetch(url: str, body: bytes | None = None) -> bytes:
    request = urllib.request.Request(url, body, {"User-Agent": "NetWasm-security-check"})
    with urllib.request.urlopen(request, timeout=60) as response:
        return response.read()


def load_pins(source_root: Path) -> dict[str, tuple[str, str]]:
    specification = importlib.util.spec_from_file_location("sbom", Path(__file__).with_name("write-release-sbom.py"))
    sbom = importlib.util.module_from_spec(specification)
    specification.loader.exec_module(sbom)
    components = json.loads((source_root / "eng/release-sbom-rules.json").read_text(encoding="utf-8"))["components"]
    pins = {}
    for name, component in components.items():
        version = sbom.pinned_version(source_root, name, component["version"])
        pins[name] = (version, component["purl"].format(version=version))
    return pins


def shipped_npm_packages(source_root: Path, closures: list[str]) -> dict[str, str]:
    found = {}
    for closure in closures:
        contents = json.loads((source_root / closure).read_text(encoding="utf-8"))
        packages = contents["selectedPackagePaths"] if "selectedPackagePaths" in contents else [contents["package"]]
        if not packages:
            raise ValueError(f"{closure} lists no npm package.")
        for package in packages:
            name, version = package["name"], package["version"]
            found[f"npm {name} {version}"] = f"pkg:npm/{name.replace('@', '%40')}@{version}"
    return found


def osv_query(purl: str) -> dict[str, object]:
    # OSV answers a GitHub package address with an empty list, whatever it knows: a repository is asked for by tag or commit.
    source = re.fullmatch(r"pkg:github/([^@]+)@(.+)", purl)
    if source is None:
        return {"package": {"purl": purl}}
    if re.fullmatch(r"[0-9a-f]{40}", source[2]):
        return {"commit": source[2]}
    return {"package": {"name": f"github.com/{source[1]}", "ecosystem": "GIT"}, "version": source[2]}


def osv_advisories(parts: dict[str, str], read: Fetch) -> dict[str, list[str]]:
    listed = [(part, purl) for part, purl in parts.items() if not purl.startswith(UNLISTED)]
    found: dict[str, list[str]] = {}
    for start in range(0, len(listed), OSV_BATCH):
        batch = listed[start:start + OSV_BATCH]
        body = json.dumps({"queries": [osv_query(purl) for _, purl in batch]}).encode()
        results = json.loads(read(OSV, body))["results"]
        if len(results) != len(batch):
            raise ValueError("OSV answered a different number of queries than it was asked.")
        for (part, _), result in zip(batch, results):
            for advisory in result.get("vulns", []):
                found.setdefault(advisory["id"], []).append(part)
    return found


def order(version: str) -> tuple[tuple[int, ...], bool, tuple[int, ...]]:
    """Sorts 11.0.0-rc.2 before 11.0.0 before 11.0.1."""
    release, _, preview = version.removeprefix("v").partition("-")
    numbers = tuple(int(part) for part in release.split("."))
    return numbers, not preview, tuple(int(part) for part in re.findall(r"\d+", preview))


def missed_node_releases(pinned: str, read: Fetch) -> list[str]:
    major = pinned.split(".")[0]
    releases = [item for item in json.loads(read(NODE, None)) if item["version"].startswith(f"v{major}.")]
    if not any(item["version"] == f"v{pinned}" for item in releases):
        raise ValueError(f"Node.js lists no release {pinned}.")
    return [f"Node.js {pinned}: {item['version'].removeprefix('v')} of {item['date']} is a security release"
            for item in releases if item["security"] and order(item["version"]) > order(pinned)]


def missed_dotnet_releases(pinned: str, read: Fetch) -> tuple[list[str], str]:
    listed = json.loads(read(DOTNET.format(channel=".".join(pinned.split(".")[:2])), None))
    if not any(item["release-version"] == pinned for item in listed["releases"]):
        raise ValueError(f".NET lists no release {pinned}.")
    problems = []
    for item in listed["releases"]:
        if item.get("security") and order(item["release-version"]) > order(pinned):
            fixed = ", ".join(cve["cve-id"] for cve in item.get("cve-list") or [])
            problems.append(f".NET {pinned}: {item['release-version']} of {item['release-date']} is a security release ({fixed})")
    return problems, listed["latest-release"]


def vendored_differences(pins: dict[str, tuple[str, str]], libraries: list[str], runtime: str, read: Fetch) -> list[str]:
    problems = []
    for library in libraries:
        text = read(VENDORED.format(version=runtime, library=library), None).decode("utf-8-sig")
        upstream = re.match(r"v?([0-9.]+)", text)
        if upstream is None:
            raise ValueError(f".NET {runtime} names no version of {library}.")
        if upstream[1] != pins[library][0]:
            problems.append(f"{library} {pins[library][0]}: .NET {runtime} vendors {upstream[1]}")
    return problems


def check(source_root: Path, closures: list[str], libraries: list[str], read: Fetch) -> tuple[list[str], list[str]]:
    pins = load_pins(source_root)
    parts = {f"{name} {version}": purl for name, (version, purl) in pins.items()} | shipped_npm_packages(source_root, closures)
    accepted = json.loads((source_root / "eng/upstream-advisories.json").read_text(encoding="utf-8"))
    advisories = osv_advisories(parts, read)
    problems = [f"{', '.join(sorted(affected))}: {advisory}, https://osv.dev/vulnerability/{advisory}"
                for advisory, affected in sorted(advisories.items()) if advisory not in accepted]
    problems += [f"eng/upstream-advisories.json: {advisory} matches no pinned part; remove it"
                 for advisory in sorted(accepted) if advisory not in advisories]
    missed, latest = missed_dotnet_releases(pins["dotnet-runtime"][0], read)
    problems += missed + missed_node_releases(pins["node"][0], read) + vendored_differences(pins, libraries, latest, read)
    return problems, sorted(part for part, purl in parts.items() if purl.startswith(UNLISTED))


def main(arguments: list[str], read: Fetch = fetch) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--source-root", type=Path, default=Path(__file__).resolve().parents[1])
    options = parser.parse_args(arguments)
    problems, unlisted = check(options.source_root, CLOSURES, ["brotli", "zlib-ng"], read)
    for problem in problems:
        print(problem)
    print(f"{len(problems)} to look at. No source lists advisories for: {', '.join(unlisted) or 'none'}.")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Write the SPDX 2.3 bill of materials of a release: its packages and the third-party parts inside each.

The parts come from the packages' own files (eng/release-sbom-rules.json says what each file is made of) and their versions
from the pins the build used. A file of code no rule describes fails the run, so a part cannot ship unlisted, and so does a
rule's part that no package holds, so the rules cannot go stale.
"""

from __future__ import annotations

import argparse
import fnmatch
import hashlib
import json
import re
import sys
import zipfile
from pathlib import Path
from urllib.parse import quote


CODE = re.compile(r"\.(dll|exe|a|lib|so(\.\d+)*|dylib|node|wasm|js|mjs|cjs)$|(^|/)bin/[^/.]+$", re.IGNORECASE)


def pinned_version(source_root: Path, name: str, pin: dict[str, str]) -> str:
    text = (source_root / pin["file"]).read_text(encoding="utf-8-sig")
    if "key" in pin:
        value: object = json.loads(text)
        for part in pin["key"].split("."):
            value = value.get(part) if isinstance(value, dict) else None
    else:
        match = re.search(pin["pattern"], text)
        value = match.group(1) if match else None
    if not isinstance(value, str) or not value:
        raise ValueError(f"{pin['file']} does not pin a version of {name}.")
    return value


def npm_components(archive: zipfile.ZipFile, names: list[str]) -> dict[str, dict[str, str]]:
    found = {}
    for name in names:
        # Only a package's own manifest: node_modules/<name> or node_modules/@<scope>/<name>.
        if not re.search(r"(^|/)node_modules/(@[^/]+/)?[^/@]+/package\.json$", name):
            continue
        package = json.loads(archive.read(name))
        identity, version = package.get("name"), package.get("version")
        if not isinstance(identity, str) or not isinstance(version, str):
            raise ValueError(f"{name} names no package and version.")
        license_name = package.get("license")
        found[f"npm:{identity}@{version}"] = {
            "name": identity,
            "version": version,
            "supplier": "NOASSERTION",
            "license": license_name if isinstance(license_name, str) else "NOASSERTION",
            "purl": f"pkg:npm/{quote(identity, safe='/')}@{version}",
        }
    if not found:
        raise ValueError("An npm rule matched files that hold no npm package.")
    return found


def package_components(
    package: str, path: Path, rules: dict[str, object], components: dict[str, dict[str, str]]
) -> set[str]:
    used: set[str] = set()
    applicable = [rule for rule in rules["files"] if any(fnmatch.fnmatchcase(package, name) for name in rule["packages"])]
    with zipfile.ZipFile(path) as archive:
        unmatched = []
        npm: list[str] = []
        for name in archive.namelist():
            rule = next((rule for rule in applicable if any(fnmatch.fnmatchcase(name, glob) for glob in rule["paths"])), None)
            if rule is None:
                if CODE.search(name):
                    unmatched.append(name)
                continue
            used.update(rule["components"])
            if rule.get("npm"):
                npm.append(name)
        if unmatched:
            raise ValueError(f"No rule says what these files of {package} are made of: {', '.join(sorted(unmatched))}")
        if npm:
            found = npm_components(archive, npm)
            components.update(found)
            used.update(found)
    return used


def spdx_id(key: str) -> str:
    # Readable, and distinct for keys that differ only in characters an SPDX identifier cannot hold.
    return f"SPDXRef-{re.sub(r'[^A-Za-z0-9.-]', '-', key)}-{hashlib.sha256(key.encode()).hexdigest()[:8]}"


def spdx_package(key: str, component: dict[str, str]) -> dict[str, object]:
    references = [("PACKAGE-MANAGER", "purl", component["purl"])]
    if "cpe" in component:
        references.append(("SECURITY", "cpe23Type", component["cpe"]))
    result: dict[str, object] = {
        "SPDXID": spdx_id(key),
        "name": component["name"],
        "versionInfo": component["version"],
        "supplier": component["supplier"],
        "downloadLocation": "NOASSERTION",
        "filesAnalyzed": False,
        "licenseConcluded": "NOASSERTION",
        "licenseDeclared": component["license"],
        "copyrightText": "NOASSERTION",
        "externalRefs": [
            {"referenceCategory": category, "referenceType": kind, "referenceLocator": locator}
            for category, kind, locator in references
        ],
    }
    if "comment" in component:
        result["comment"] = component["comment"]
    return result


def create_sbom(
    manifest: dict[str, object], packages: Path, source_root: Path, rules: dict[str, object], created: str
) -> dict[str, object]:
    version = manifest["releaseVersion"]
    components: dict[str, dict[str, str]] = {}
    for key, component in rules["components"].items():
        pinned = pinned_version(source_root, key, component["version"])
        components[key] = {
            **component,
            "version": pinned,
            **{field: component[field].replace("{version}", pinned) for field in ("purl", "cpe") if field in component},
        }
    contained = {}
    for package in manifest["packages"]:
        contained[package] = package_components(package, packages / f"{package}.{version}.nupkg", rules, components)
    used = set().union(*contained.values())
    unused = set(rules["components"]) - used
    if unused:
        raise ValueError(f"No package holds these parts: {', '.join(sorted(unused))}")

    first_party = {
        f"nuget:{package}": {
            "name": package,
            "version": version,
            "supplier": "Person: Zion Sati",
            "license": "NOASSERTION",
            "purl": f"pkg:nuget/{package}@{version}",
        }
        for package in manifest["packages"]
    }
    relationships = [
        {"spdxElementId": "SPDXRef-DOCUMENT", "relationshipType": "DESCRIBES", "relatedSpdxElement": spdx_id(key)}
        for key in first_party
    ]
    for package, parts in contained.items():
        relationships += [
            {
                "spdxElementId": spdx_id(f"nuget:{package}"),
                "relationshipType": "CONTAINS",
                "relatedSpdxElement": spdx_id(part),
            }
            for part in sorted(parts)
        ]
    body = {
        "packages": [spdx_package(key, value) for key, value in first_party.items()]
        + [spdx_package(key, components[key]) for key in sorted(used)],
        "relationships": relationships,
    }
    digest = hashlib.sha256(json.dumps(body, sort_keys=True).encode()).hexdigest()
    return {
        "spdxVersion": "SPDX-2.3",
        "dataLicense": "CC0-1.0",
        "SPDXID": "SPDXRef-DOCUMENT",
        "name": f"NetWasm {version}",
        "documentNamespace": f"{manifest['repositoryUrl']}/releases/tag/{manifest['releaseTag']}/sbom/{digest}",
        "creationInfo": {"created": created, "creators": ["Tool: NetWasm-write-release-sbom", "Person: Zion Sati"]},
        "hasExtractedLicensingInfos": [
            {
                "licenseId": "LicenseRef-IANA-public-domain",
                "name": "IANA Time Zone Database public domain statement",
                "extractedText": "The time zone data is in the public domain.",
            }
        ],
        **body,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--packages", type=Path, required=True)
    parser.add_argument("--source-root", type=Path, required=True)
    parser.add_argument("--rules", type=Path, default=Path(__file__).with_name("release-sbom-rules.json"))
    parser.add_argument("--created", required=True, help="the document's time, as 2026-01-31T00:00:00Z")
    parser.add_argument("--output", type=Path, required=True)
    arguments = parser.parse_args()
    if not re.fullmatch(r"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ", arguments.created):
        parser.error("--created must be a UTC time such as 2026-01-31T00:00:00Z")
    try:
        sbom = create_sbom(
            json.loads(arguments.manifest.read_text(encoding="utf-8")),
            arguments.packages,
            arguments.source_root,
            json.loads(arguments.rules.read_text(encoding="utf-8")),
            arguments.created,
        )
    except (OSError, ValueError, zipfile.BadZipFile) as error:
        print(error, file=sys.stderr)
        return 1
    arguments.output.write_text(json.dumps(sbom, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())

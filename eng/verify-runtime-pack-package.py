#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Verify that a Runtime.Pack package owns its exact, path-clean link closure."""

from __future__ import annotations

import argparse
import hashlib
import json
import zipfile
from pathlib import Path
from xml.etree import ElementTree

# A runtime pack carries every collector for every target.
TARGETS = ("wasm32", "wasm64")
GARBAGE_COLLECTORS = ("Compact", "NetWasm", "NetWasmGen", "Bump")


def inspect(package: Path, pins_root: Path, version: str) -> None:
    pins = json.loads((pins_root / "eng/toolchain.json").read_text(encoding="utf-8"))
    policy = json.loads((pins_root / "src/NetWasm.Runtime.Pack/runtime/runtime-policy.json").read_text(
        encoding="utf-8"))
    expected_name = f"NetWasm.Runtime.Pack.{version}.nupkg"
    if package.name != expected_name:
        raise ValueError("Runtime-pack package identity mismatch.")

    with zipfile.ZipFile(package) as archive:
        if archive.testzip() is not None:
            raise ValueError("Runtime-pack archive is corrupt.")
        names = archive.namelist()
        if len(names) != len(set(names)):
            raise ValueError("Runtime-pack archive has duplicate entries.")
        manifest = json.loads(archive.read("runtime/runtime-pack.json"))
        if manifest.get("schemaVersion") != 7 or manifest.get("emscriptenVersion") != pins["emscripten"]:
            raise ValueError("Runtime-pack manifest uses an unexpected source version.")
        exports = manifest.get("exports")
        if not isinstance(exports, list) or not exports or \
                any(not isinstance(name, str) or not name for name in exports) or \
                len(exports) != len(set(exports)):
            raise ValueError("Runtime-pack export inventory is invalid.")
        if any(name.startswith("test_") for name in exports):
            raise ValueError("Runtime-pack export inventory contains a test-only export.")
        export_lines = archive.read("runtime/runtime-exports.txt").decode("utf-8").splitlines()
        if export_lines != exports:
            raise ValueError("Runtime-pack export file does not match its manifest.")
        targets = manifest.get("targets", [])
        pairs = [(target.get("target"), target.get("garbageCollector")) for target in targets]
        expected_pairs = {(target, collector) for target in TARGETS for collector in GARBAGE_COLLECTORS}
        if len(pairs) != len(expected_pairs) or set(pairs) != expected_pairs:
            raise ValueError("Runtime-pack target inventory is incomplete.")
        if manifest.get("defaultGarbageCollector") not in GARBAGE_COLLECTORS or \
                manifest.get("defaultGarbageCollector") != policy["defaultGarbageCollector"]:
            raise ValueError("Runtime-pack default collector does not match source policy.")

        expected_archives: set[str] = set()
        forbidden = (
            b"/" + b"Users" + b"/",
            b"/" + b"home" + b"/",
            b"/" + b"var" + b"/" + b"folders" + b"/",
            b"/" + b"tmp" + b"/",
        )
        for target in targets:
            name = target["target"]
            collector = target["garbageCollector"].lower()
            layout = json.loads(archive.read(f"runtime/{name}/{collector}/layout.json"))
            if layout.get("schemaVersion") != 1 or layout.get("target") != name or \
                    layout.get("runtimeFootprintBytes") != target.get("runtimeFootprintBytes"):
                raise ValueError("Runtime-pack collector layout does not match its manifest.")
            speed = target.get("speed")
            if not isinstance(speed, dict) or not isinstance(speed.get("runtimeFootprintBytes"), int) or \
                    speed["runtimeFootprintBytes"] <= 0:
                raise ValueError("Runtime-pack speed profile is invalid.")
            speed_layout = json.loads(archive.read(f"runtime/{name}/{collector}/speed/layout.json"))
            if speed_layout.get("schemaVersion") != 1 or speed_layout.get("target") != name or \
                    speed_layout.get("runtimeFootprintBytes") != speed["runtimeFootprintBytes"]:
                raise ValueError("Runtime-pack speed layout does not match its manifest.")
            required = policy["targets"][name]["systemLibraries"]
            closure = target["systemLibraries"]
            if closure.get("names") != required or len(closure.get("assets", [])) != len(required):
                raise ValueError(f"Runtime-pack {name} system-library inventory is incomplete.")
            exception_required = policy["targets"][name].get("exceptionSystemLibraries", [])
            exception_closure = target.get("exceptionSystemLibraries", {})
            if exception_closure.get("names", []) != exception_required or \
                    len(exception_closure.get("assets", [])) != len(exception_required):
                raise ValueError(f"Runtime-pack {name} C++ exception library inventory is incomplete.")
            assets = [target["runtimeArchive"], target["collectorArchive"],
                      target["platformArchives"]["wasi"], target["platformArchives"]["noWasi"],
                      speed["runtimeArchive"], speed["collectorArchive"],
                      speed["platformArchives"]["wasi"], speed["platformArchives"]["noWasi"],
                      target["allowedUndefinedSymbols"], target["emscriptenArchives"]["support"],
                      target["emscriptenArchives"]["standIns"], target["barebonesAllocator"],
                      target["barebonesOverwritingFree"], target["barebonesMath"],
                      target["barebonesSpeedMath"], *closure["assets"],
                      *exception_closure.get("assets", [])]
            expected_paths = [f"{name}/{collector}/libnetwasm-runtime.a", f"{name}/{collector}/libgc.a",
                              f"{name}/{collector}/libnetwasm-runtime-wasi.a",
                              f"{name}/{collector}/libnetwasm-runtime-nowasi.a",
                              f"{name}/{collector}/speed/libnetwasm-runtime.a", f"{name}/{collector}/speed/libgc.a",
                              f"{name}/{collector}/speed/libnetwasm-runtime-wasi.a",
                              f"{name}/{collector}/speed/libnetwasm-runtime-nowasi.a",
                              f"{name}/allowed-undefined-symbols.txt",
                              f"{name}/libnetwasm-emscripten-support.a",
                              f"{name}/libnetwasm-emscripten-stand-ins.a",
                              f"{name}/libnetwasm-emscripten-allocator.a",
                              f"{name}/libnetwasm-emscripten-overwriting-free.a",
                              f"{name}/libnetwasm-emscripten-math.a",
                              f"{name}/libnetwasm-emscripten-math-speed.a", *(
                f"{name}/system-libraries/{library}" for library in required), *(
                f"{name}/system-libraries/{library}" for library in exception_required)]
            if [asset.get("path") for asset in assets] != expected_paths:
                raise ValueError(f"Runtime-pack {name} archive paths are unexpected.")
            allowed_symbols = archive.read(
                f"runtime/{name}/allowed-undefined-symbols.txt")
            if allowed_symbols != b"emscripten_notify_memory_growth\n":
                raise ValueError(f"Runtime-pack {name} allowed import policy is unexpected.")
            for asset in assets:
                entry = "runtime/" + asset["path"]
                data = archive.read(entry)
                if hashlib.sha256(data).hexdigest() != asset.get("sha256"):
                    raise ValueError(f"Runtime-pack archive digest mismatch: {entry}")
                path_clean = data.replace(b"/tmp/tmpnam_XXXXXX\x00", b"")
                path_clean = path_clean.replace(b"/tmp/tmpfile_XXXXXX\x00", b"")
                if any(pattern in path_clean for pattern in forbidden):
                    raise ValueError(f"Runtime-pack archive contains a machine path: {entry}")
                if entry.endswith(".a"):
                    expected_archives.add(entry)
        if {name for name in names if name.endswith(".a")} != expected_archives:
            raise ValueError("Runtime-pack package has an extra or missing static archive.")
        license_text = archive.read("LICENSE.txt").decode("utf-8")
        if any(title not in license_text for title in (
            "=== NetWasm runtime support: MIT, except separately identified collectors ===", "=== Emscripten notice ===",
            "=== musl libc notice ===", "=== LLVM compiler-rt notice ===",
            "=== NetWasmGC LICENSE ===", "=== NetWasmGC NOTICE ===",
        )):
            raise ValueError("Runtime-pack package is missing an upstream notice.")
        nuspec_name = next(name for name in names if name.endswith(".nuspec"))
        nuspec = ElementTree.fromstring(archive.read(nuspec_name))
        license_element = nuspec.find(".//{*}license")
        if license_element is None or license_element.get("type") != "file" or license_element.text != "LICENSE.txt":
            raise ValueError("Runtime-pack NuGet license metadata does not name its notice file.")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package", type=Path, required=True)
    parser.add_argument("--pins-root", type=Path, required=True)
    parser.add_argument("--version", required=True)
    args = parser.parse_args()
    inspect(args.package, args.pins_root, args.version)
    print(f"Verified {args.package.name} runtime closure")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

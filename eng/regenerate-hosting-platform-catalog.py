#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Regenerate the Hosting WASI 0.3 provider catalog and the TypeScript types of the interfaces an app can serve."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


WASI_PACKAGES = ("cli", "clocks", "filesystem", "http", "random", "sockets")


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def resolve_node(explicit: str | None) -> str:
    candidate = explicit or os.environ.get("NETWASM_NODE_PATH") \
        or os.environ.get("EMSDK_NODE") or shutil.which("node")
    if not candidate:
        raise RuntimeError(
            "Node was not found; activate Emscripten or pass --node explicitly")
    return str(Path(candidate).resolve())


def run(arguments: list[str], *, capture: bool = False) -> bytes:
    result = subprocess.run(
        arguments,
        check=False,
        stdout=subprocess.PIPE if capture else None,
        stderr=None,
    )
    if result.returncode != 0:
        raise RuntimeError(
            f"command failed with exit code {result.returncode}: {arguments[0]}")
    return result.stdout if capture else b""


def select_asset(manifest: dict[str, object], asset_id: str) -> dict[str, object]:
    assets = manifest.get("assets")
    if not isinstance(assets, list):
        raise RuntimeError("the Toolchain manifest has no asset inventory")
    matches = [asset for asset in assets
               if isinstance(asset, dict) and asset.get("id") == asset_id]
    if len(matches) != 1:
        raise RuntimeError(f"the Toolchain manifest does not select one '{asset_id}' asset")
    return matches[0]


def stage_wit(repository: Path, destination: Path) -> None:
    source = repository / "wit/wasi-0.3.2"
    dependencies = destination / "deps"
    dependencies.mkdir()
    for package in WASI_PACKAGES:
        shutil.copytree(source / package, dependencies / f"wasi-{package}")
    # wasi:tls is a Preview 3 draft outside WASI 0.3.2's release; the Toolchain's command world pins its copy.
    shutil.copytree(repository / "src/NetWasm.Toolchain/wit/deps/wasi-tls", dependencies / "wasi-tls")
    shutil.copy2(
        repository / "wit/netwasm-hosting-platform-1.0.0/world.wit",
        destination / "world.wit")


def normalize_wit(
    node: str,
    runner: Path,
    module: Path,
    source: Path,
) -> bytes:
    return run([
        node,
        str(runner),
        str(module),
        "component",
        "wit",
        str(source),
        "--json",
        "--no-docs",
    ], capture=True)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--node")
    parser.add_argument("--wasm-tools-module")
    arguments = parser.parse_args()

    repository = Path(__file__).resolve().parent.parent
    toolchain = repository / "src/NetWasm.Toolchain"
    manifest = json.loads((toolchain / "toolchain-manifest.json").read_text())
    wasm_tools_asset = select_asset(manifest, "wasm-tools.module")
    module = Path(
        arguments.wasm_tools_module
        or os.environ.get("NETWASM_WASM_TOOLS_MODULE_PATH", "")
        or toolchain / "platform-assets/wasm-tools/wasm-tools.wasm"
    ).resolve()
    node = resolve_node(arguments.node)
    runner = toolchain / "JavaScript/run-wasm-tools.mjs"
    generator = repository / "tools/NetWasm.Hosting.Generator/NetWasm.Hosting.Generator.csproj"
    outputs = (
        repository / "src/NetWasm.Hosting/JavaScript/platform-provider-catalog.generated.mjs",
        repository / "src/NetWasm.Sdk/Sdk/netwasm-wasi.d.ts",
    )
    with tempfile.TemporaryDirectory(prefix="netwasm-hosting-catalog-") as temporary_root:
        temporary = Path(temporary_root)
        first_source = temporary / "first-source"
        second_source = temporary / "second-source"
        first_source.mkdir()
        second_source.mkdir()
        stage_wit(repository, first_source)
        stage_wit(repository, second_source)
        first_json = normalize_wit(node, runner, module, first_source)
        second_json = normalize_wit(node, runner, module, second_source)
        if first_json != second_json:
            raise RuntimeError("normalized Hosting platform WIT is not deterministic")

        normalized = temporary / "normalized.json"
        normalized.write_bytes(first_json)
        first_outputs = [temporary / f"first-{output.name}" for output in outputs]
        second_outputs = [temporary / f"second-{output.name}" for output in outputs]
        for candidates in (first_outputs, second_outputs):
            run([
                "dotnet",
                "run",
                "--project",
                str(generator),
                "--",
                str(normalized),
                *map(str, candidates),
            ])
        for output, first, second in zip(outputs, first_outputs, second_outputs, strict=True):
            if first.read_bytes() != second.read_bytes():
                raise RuntimeError(f"{output.name} is not generated deterministically")
            shutil.copyfile(first, output)


if __name__ == "__main__":
    main()

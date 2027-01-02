#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

# Builds RelaxedSimd.cs with and without relaxed SIMD at each of the compiler's modes and runs each build in Wasmtime,
# Node.js and Playwright's browsers. An engine without relaxed SIMD skips the relaxed builds by name.
# usage: run.sh [engine...]
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
fixture="$repo_root/tests/end-to-end/relaxed-simd"
artifacts="${NETWASM_RELAXED_SIMD_ARTIFACT_DIR:-$fixture/artifacts}"
compiler="$repo_root/src/NetWasm.Compiler.Cli/bin/Release/net10.0/nwc.dll"
corelib="$repo_root/src/NetWasm.CoreLib/bin/Release/net10.0/NetWasm.CoreLib.dll"
csc="$(dirname "$(readlink -f "$(command -v dotnet)")")/sdk/$(cd "$repo_root" && dotnet --version)/Roslyn/bincore/csc.dll"
engines=("$@")
[[ $# -gt 0 ]] || engines=(wasmtime node chromium firefox webkit)

mkdir -p "$artifacts"
dotnet "$csc" -nologo -noconfig -nostdlib -langversion:latest -nullable:enable -deterministic+ -optimize+ -target:library \
  -reference:"$corelib" -out:"$artifacts/RelaxedSimd.dll" "$fixture/RelaxedSimd.cs"

for optimization in O0 O3 Oz; do
  for relaxed in + -; do
    name="$artifacts/relaxed-simd-$optimization$relaxed"
    dotnet "$compiler" -nologo "$artifacts/RelaxedSimd.dll" -r:"$corelib" -target:coremodule -wit:"$fixture/wit" \
      -optimize:"$optimization" -relaxedsimd"$relaxed" -runtimelayout:"$name.layout.json" -out:"$name.application.wasm"
    "$repo_root/eng/build-netwasm-runtime.sh" --runtime-layout "$name.layout.json" --target wasm32 --configuration release \
      --plain-core-module --output "$name.runtime.wasm"
    dotnet "$compiler" componentize -nologo -plaincoremodule -coremodule:"$name.application.wasm" \
      -runtimemodule:"$name.runtime.wasm" -wit:"$fixture/wit" -platform:wasm32 -optimize:"$optimization" \
      -relaxedsimd"$relaxed" -out:"$name.wasm" -manifest:"$name.manifest.json"
    echo "== $optimization -relaxedsimd$relaxed"
    node "$fixture/run-engines.mjs" "$name.wasm" "${engines[@]}"
  done
done

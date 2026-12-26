#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
source "$repo_root/tests/end-to-end/binaryen-features.sh"
artifact_root="${NETWASM_COMPONENT_MIXED_ARTIFACT_DIR:-$repo_root/tests/end-to-end/component-model/artifacts/mixed-boundary}"
toolchain="$repo_root/eng/toolchain.json"
sdk_version="$(node -p 'require(process.argv[1]).dotnetSdk' "$toolchain")"
corelib="$repo_root/src/NetWasm.CoreLib/bin/Release/net10.0/NetWasm.CoreLib.dll"
compiler="$repo_root/src/NetWasm.Compiler.Cli/bin/Release/net10.0/nwc.dll"
wit="$repo_root/tests/end-to-end/component-model/fixtures/mixed-boundary-wit"
host_generator="$repo_root/tests/NetWasm.Testing.HostGenerator/bin/Release/net10.0/NetWasm.Testing.HostGenerator.dll"

mkdir -p "$artifact_root"
dotnet build "$repo_root/NetWasm.slnx" -c Release --nologo \
    > "$artifact_root/build.log"
csc="$(dirname "$(command -v dotnet)")/sdk/$sdk_version/Roslyn/bincore/csc.dll"
dotnet "$csc" -nologo -noconfig -nostdlib -langversion:latest \
    -warnaserror+ -nullable:enable -deterministic+ -optimize+ -target:library \
    -runtimemetadataversion:v4.0.30319 -reference:"$corelib" \
    -out:"$artifact_root/MixedBoundaryComponent.dll" \
    "$repo_root/tests/end-to-end/component-model/fixtures/MixedBoundaryComponent.cs"

for target in wasm32 wasm64; do
    for repeat in first second; do
        dotnet "$compiler" \
            "$artifact_root/MixedBoundaryComponent.dll" \
            -r:"$corelib" \
            -target:library \
            -wit:"$wit" -platform:"$target" -jsexportboundary+ \
            -out:"$artifact_root/application.$target.$repeat.wasm" \
            -interopmanifest:"$artifact_root/interop.$target.$repeat.json" \
            -runtimelayout:"$artifact_root/runtime-layout.$target.$repeat.json"
    done
    for artifact in application interop runtime-layout; do
        suffix=wasm
        [[ "$artifact" = interop || "$artifact" = runtime-layout ]] && suffix=json
        [[ "$artifact" = browser-host ]] && suffix=mjs
        cmp "$artifact_root/$artifact.$target.first.$suffix" \
            "$artifact_root/$artifact.$target.second.$suffix"
    done
    wasm-tools validate "$artifact_root/application.$target.first.wasm" --features all
    "$repo_root/eng/build-netwasm-runtime.sh" \
        --runtime-layout "$artifact_root/runtime-layout.$target.first.json" \
        --target "$target" --configuration release \
        --output "$artifact_root/runtime.$target.wasm"
    mapfile -t merge_features < <(netwasm_binaryen_features "$target")
    merge_features+=(-g)
    wasm-merge \
        "$artifact_root/application.$target.first.wasm" netwasm.application.v1 \
        "$artifact_root/runtime.$target.wasm" netwasm.runtime.v1 \
        "${merge_features[@]}" \
        -o "$artifact_root/merged.$target.wasm"
    wasm-tools validate "$artifact_root/merged.$target.wasm" --features all
    dotnet "$host_generator" "$artifact_root/merged.$target.wasm" "$artifact_root/interop.$target.first.json" \
        "$repo_root/src/NetWasm.Hosting/JavaScript" "$artifact_root/program.$target.mjs"
    for runner in run-mixed-boundary.mjs run-mixed-boundary-playwright.mjs; do
        node "$repo_root/tests/end-to-end/component-model/$runner" \
            "$artifact_root/merged.$target.wasm" \
            "$artifact_root/interop.$target.first.json" \
            "$artifact_root/program.$target.mjs" \
            "$target"
    done
done

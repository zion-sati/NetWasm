#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

# A read inside a synchronous export throws when its data has not arrived, and the host still has the
# address the data goes to. The data arrives after the exception: it lands in memory the program does
# not use for anything else. A wait with a timeout throws there too, and does not end the program.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
artifact_root="${NETWASM_SYNCHRONOUS_WAIT_ARTIFACT_DIR:-$repo_root/tests/end-to-end/component-model/artifacts/synchronous-wait}"
toolchain="$repo_root/eng/toolchain.json"
sdk_version="$(node -p 'require(process.argv[1]).dotnetSdk' "$toolchain")"
wasmtime_version="$(node -p 'require(process.argv[1]).wasmtime' "$toolchain")"
corelib="$repo_root/src/NetWasm.CoreLib/bin/Release/net10.0/NetWasm.CoreLib.dll"
compiler="$repo_root/src/NetWasm.Compiler.Cli/bin/Release/net10.0/nwc.dll"
wit="$artifact_root/wit"
wit_bindgen="$artifact_root/wit-tool/bin/netwasm-wit-bindgen"
world="netwasm:test-waits/synchronous-wait@1.0.0"

for tool in dotnet node wasm-tools wasmtime; do
    command -v "$tool" >/dev/null || {
        echo "missing required tool: $tool" >&2
        exit 1
    }
done
[[ "$(dotnet --version)" = "$sdk_version" ]]
[[ "$(wasmtime --version | cut -d' ' -f2)" = "$wasmtime_version" ]]

mkdir -p "$artifact_root"
rm -rf "$wit" "$artifact_root/wit-tool"
mkdir -p "$wit/deps"
cp "$repo_root/tests/end-to-end/component-model/fixtures/synchronous-wait-wit/world.wit" "$wit/"
for package in cli clocks filesystem random sockets; do
    cp -r "$repo_root/wit/wasi-0.3.2/$package" "$wit/deps/wasi-$package"
done
for project in src/NetWasm.CoreLib/NetWasm.CoreLib.csproj src/NetWasm.Compiler.Cli/NetWasm.Compiler.Cli.csproj \
    tools/NetWasm.Wit.Bindings/NetWasm.Wit.Bindings.csproj; do
    dotnet build "$repo_root/$project" -c Release --nologo > "$artifact_root/build.log" || {
        cat "$artifact_root/build.log" >&2
        exit 1
    }
done
bash "$repo_root/eng/prepare-wit-bindings-test-tool.sh" "$artifact_root/wit-tool"
"$wit_bindgen" --wit "$wit" --world "$world" --output "$artifact_root/SynchronousWaitBindings.cs"

csc="$(dirname "$(command -v dotnet)")/sdk/$sdk_version/Roslyn/bincore/csc.dll"
dotnet "$csc" -nologo -noconfig -nostdlib -langversion:latest \
    -warnaserror+ -nullable:enable -deterministic+ -optimize+ -unsafe+ -target:library \
    -runtimemetadataversion:v4.0.30319 -reference:"$corelib" \
    -out:"$artifact_root/SynchronousWaitComponent.dll" \
    "$artifact_root/SynchronousWaitBindings.cs" \
    "$repo_root/tests/end-to-end/component-model/fixtures/SynchronousWaitComponent.cs"
dotnet "$compiler" "$artifact_root/SynchronousWaitComponent.dll" \
    -r:"$corelib" -target:function \
    -entry:'NetWasm.Wit.Netwasm.Test.Waits._1._0._0.SynchronousWaitExports::Run' \
    -wit:"$wit" -world:"$world" -platform:wasm32 \
    -out:"$artifact_root/application.wasm" \
    -runtimelayout:"$artifact_root/runtime-layout.json"
"$repo_root/eng/build-netwasm-runtime.sh" \
    --runtime-layout "$artifact_root/runtime-layout.json" \
    --target wasm32 --configuration release \
    --output "$artifact_root/runtime.wasm"
dotnet "$compiler" componentize -optimize:none \
    -coremodule:"$artifact_root/application.wasm" \
    -runtimemodule:"$artifact_root/runtime.wasm" \
    -wit:"$wit" -world:"$world" -platform:wasm32 \
    -out:"$artifact_root/component.wasm" \
    -manifest:"$artifact_root/manifest.json"
wasm-tools validate "$artifact_root/component.wasm" --features all

# The input arrives a second after the read and well before the program looks at its blocks.
probe() {
    { sleep 1; printf '%0200d' 0; sleep 3; } |
        timeout 30 wasmtime run --invoke "$1" "$artifact_root/component.wasm" \
            2> "$artifact_root/wasmtime.stderr" || true
}
expect() {
    local result
    result="$(probe "$1")"
    [[ "$result" = "\"$2\"" ]] || {
        echo "$1 returned '$result', not '$2': $(cat "$artifact_root/wasmtime.stderr")" >&2
        exit 1
    }
}
expect 'probe(false)' 'no read, 0 bytes changed'
expect 'probe(true)' 'refused, 0 bytes changed'
expect 'probe-timed()' 'refused'
printf 'Input that arrives after a refused synchronous read PASS\n'

#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT
# Builds the compiler tests' oracle libm: musl's math functions from Emscripten's libc, the C library every NetWasm
# program links, as standalone Wasm modules that the simulated runtime (tests/NetWasm.Compiler.Tests/Correctness/
# netwasm-oracle.mjs) instantiates for the imports CoreLib's Math and MathF make. The functions are the EntryPoints
# of src/NetWasm.CoreLib/Runtime/RuntimeImports.Libm.cs, then the references below. Run it after changing those
# declarations, the references or eng/toolchain.json's Emscripten version; oracle-libm.test.mjs checks the modules
# match them.
#
# usage: eng/build-oracle-libm.sh
#   NETWASM_EMSDK_ROOT   the pinned Emscripten SDK (EMSDK_ROOT also serves)
set -euo pipefail

repo_root="$(cd "$(dirname "$0")/.." && pwd)"
toolchain="$repo_root/eng/toolchain.json"
declarations="$repo_root/src/NetWasm.CoreLib/Runtime/RuntimeImports.Libm.cs"
output="$repo_root/tests/NetWasm.Compiler.Tests/Correctness"

# Every tool and input is checked before anything builds.
command -v node >/dev/null || { echo "missing required tool: node" >&2; exit 1; }
[[ -f "$toolchain" ]] || { echo "missing $toolchain" >&2; exit 1; }
[[ -f "$declarations" ]] || { echo "missing $declarations" >&2; exit 1; }
emsdk_root="${NETWASM_EMSDK_ROOT:-${EMSDK_ROOT:-}}"
[[ -n "$emsdk_root" && -f "$emsdk_root/emsdk_env.sh" ]] || {
    echo "set NETWASM_EMSDK_ROOT to the pinned emsdk installation" >&2
    exit 1
}
export EMSDK_QUIET=1
source "$emsdk_root/emsdk_env.sh"
command -v emcc >/dev/null || { echo "missing emcc in $emsdk_root" >&2; exit 1; }
emscripten_version="$(node -p 'require(process.argv[1]).emscripten' "$toolchain")"
actual_emscripten="$(emcc --version | sed -nE '1s/.*\) ([0-9]+(\.[0-9]+)+)([-+][^ ]+)? .*/\1/p')"
[[ "$actual_emscripten" = "$emscripten_version" ]] || {
    echo "Emscripten $emscripten_version is required; found $actual_emscripten" >&2
    exit 1
}

functions=()
while IFS= read -r name; do functions+=("$name"); done < <(
    sed -nE 's/.*EntryPoint = "([a-z0-9]+)".*/\1/p' "$declarations")
[[ ${#functions[@]} -gt 0 ]] || { echo "no EntryPoints in $declarations" >&2; exit 1; }
# References: musl functions CoreLib does not import, because it calls a managed port of each instead, which
# MathPortsMatchMuslCompilationTests compares with musl's own (double.Exp2 ports exp2).
references=(exp2)
functions+=("${references[@]}")
exported="$(printf '_%s,' "${functions[@]}")_malloc"

work="$(mktemp -d "${TMPDIR:-/tmp}/oracle-libm.XXXXXX")"
trap 'rm -rf "$work"' EXIT
printf '' > "$work/empty.c"
for target in wasm32 wasm64; do
    memory64=()
    [[ "$target" = wasm64 ]] && memory64=(-sMEMORY64=1)
    emcc -O2 "${memory64[@]}" -sSTANDALONE_WASM=1 --no-entry -sEXPORTED_FUNCTIONS="$exported" \
        -o "$output/oracle-libm-$target.wasm" "$work/empty.c"
done
node -e 'const [file, emscripten, count, ...names] = process.argv.slice(1);
    require("fs").writeFileSync(file, JSON.stringify(
        { emscripten, functions: names, references: names.slice(names.length - Number(count)) }, null, 2) + "\n")' \
    "$output/oracle-libm.json" "$emscripten_version" "${#references[@]}" "${functions[@]}"
echo "built oracle libm (${#functions[@]} functions, Emscripten $emscripten_version) in $output"

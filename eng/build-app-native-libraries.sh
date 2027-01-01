#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

# Builds NetWasm.App.Runtime's compression and cryptography archives for both widths where the project's own build looks
# for them, up to NETWASM_COMPILE_JOBS side by side. The project builds them one after another, while nothing else is left
# to build; started before the build and beside other steps, this leaves it nothing to do. The project still decides: an
# archive that is missing, or older than what it is made from, it builds itself.
#
# With NETWASM_NATIVE_LIBRARY_STORE it takes the archives from that directory where all are there, and otherwise builds them
# and leaves them there. It does not ask what they were made from: whoever keeps the directory names it by that, as CI does
# by the hash of every input. The copies are new files, so the project does not take them for older than their sources.
#
# usage: build-app-native-libraries.sh [configuration]
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=side-by-side.sh
source "$repo_root/eng/side-by-side.sh"
side_by_side_limit="${NETWASM_COMPILE_JOBS:-1}"
[[ "$side_by_side_limit" =~ ^[1-9][0-9]*$ ]] || {
  echo "NETWASM_COMPILE_JOBS must be a positive whole number" >&2
  exit 2
}
output="$repo_root/src/NetWasm.App.Runtime/bin/${1:-Release}/net10.0/native"

store="${NETWASM_NATIVE_LIBRARY_STORE:-}"
crypto=libSystem.Security.Cryptography.Native.OpenSsl.a
compression=libSystem.IO.Compression.Native.a

# Copies every archive from one directory to another.
copy_archives() {
  local target
  for target in wasm32 wasm64; do
    mkdir -p "$2/$target"
    cp "$1/$target/$crypto" "$1/$target/$compression" "$2/$target/"
  done
}

if [[ -n "$store" && -s "$store/wasm32/$crypto" && -s "$store/wasm64/$crypto" &&
      -s "$store/wasm32/$compression" && -s "$store/wasm64/$compression" ]]; then
  copy_archives "$store" "$output"
  echo "Took NetWasm.App.Runtime's native libraries from $store."
  exit 0
fi
for target in wasm32 wasm64; do
  start_side_by_side bash "$repo_root/eng/build-crypto-native.sh" --target "$target" \
    --output "$output/$target/$crypto"
done
for target in wasm32 wasm64; do
  start_side_by_side bash "$repo_root/eng/build-compression-native.sh" --target "$target" \
    --output "$output/$target/$compression"
done
finish_side_by_side
if [[ -n "$store" ]]; then copy_archives "$output" "$store"; fi
echo "Built NetWasm.App.Runtime's native libraries in $SECONDS s."

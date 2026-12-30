#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

# Builds NetWasm.App.Runtime's compression and cryptography archives for both widths where the project's own build looks
# for them, up to NETWASM_COMPILE_JOBS side by side. The project builds them one after another, while nothing else is left
# to build; started before the build and beside other steps, this leaves it nothing to do. The project still decides: an
# archive that is missing, or older than what it is made from, it builds itself.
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

for target in wasm32 wasm64; do
  start_side_by_side bash "$repo_root/eng/build-crypto-native.sh" --target "$target" \
    --output "$output/$target/libSystem.Security.Cryptography.Native.OpenSsl.a"
done
for target in wasm32 wasm64; do
  start_side_by_side bash "$repo_root/eng/build-compression-native.sh" --target "$target" \
    --output "$output/$target/libSystem.IO.Compression.Native.a"
done
finish_side_by_side
echo "Built NetWasm.App.Runtime's native libraries in $SECONDS s."

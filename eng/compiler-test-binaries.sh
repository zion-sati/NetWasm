#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

set -euo pipefail

if [[ "$#" -ne 2 || ( "$1" != pack && "$1" != unpack ) ]]; then
  cat >&2 <<'EOF'
Usage: compiler-test-binaries.sh pack|unpack <archive.tar.zst>

pack keeps everything a build added to this checkout, except the npm modules. unpack puts it into another checkout
of the same commit at the same path: the files name that path. The NuGet packages come from a restore there.
EOF
  exit 64
fi

archive="$(python3 -c 'import os, sys; print(os.path.abspath(sys.argv[1]))' "$2")"
cd "$(dirname "${BASH_SOURCE[0]}")/.."

if [[ "$1" == unpack ]]; then
  tar --zstd --extract --file "$archive"
  exit
fi

files="$(mktemp)"
trap 'rm -f "$files"' EXIT
git ls-files -z --others --directory | { grep -z -v -E '(^|/)node_modules/$' || true; } > "$files"
if [[ ! -s "$files" ]]; then
  echo "The checkout has no build output to pack." >&2
  exit 1
fi
mkdir -p "$(dirname "$archive")"
tar --create --null --files-from "$files" --file - | zstd -T0 -3 --quiet --force -o "$archive"
printf 'Packed %s into %s bytes\n' "$(tr -cd '\0' < "$files" | wc -c)" "$(wc -c < "$archive")"

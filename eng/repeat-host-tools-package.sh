#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

# Builds a host-tools package again on another machine than the first and requires the same bytes. The native linker and
# the system's libraries come with the runner's image, and two jobs of one run can get two versions of it while a new
# one rolls out. Then the bytes may rightly differ, so this machine builds both of the packages it compares. It does so too
# when it is given no first package.
set -euo pipefail

if [[ "$#" -ne 3 && "$#" -ne 5 ]]; then
  echo "usage: eng/repeat-host-tools-package.sh <rid> <version> <input-cache> [<first-package> <image-of-first>]" >&2
  exit 2
fi

rid="$1"
version="$2"
input_cache="$3"
first_package="${4:-}"
first_image="${5:-}"
eng="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

image="${ImageOS:-} ${ImageVersion:-}"
if [[ "$#" -eq 3 || -z "${ImageOS:-}" || -z "${ImageVersion:-}" || "$first_image" != "$image" ]]; then
  if [[ "$#" -eq 5 ]]; then
    echo "The first package was built on image '$first_image' and this is '$image': building it here as well."
    test -f "$first_package" || { echo "First host-tools package is missing: $first_package" >&2; exit 1; }
  fi
  here="$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/netwasm-host-first.XXXXXX")"
  trap 'rm -rf "$here"' EXIT
  python3 "$eng/build-host-tools-package.py" \
    --rid "$rid" --version "$version" --output "$here" --cache "$input_cache"
  first_package="$here/NetWasm.HostTools.$rid.$version.nupkg"
fi
bash "$eng/verify-host-tools-repeatability.sh" "$rid" "$version" "$input_cache" "$first_package"

# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

# Sourced by end-to-end runners: netwasm_binaryen_features TARGET prints, one per line, the Binaryen features the
# compiler links and optimizes NetWasm modules with (binaryen-features.txt), so a runner's own wasm-merge or wasm-opt
# accepts what the compiler's link writes. Use: mapfile -t features < <(netwasm_binaryen_features "$target")
netwasm_binaryen_features() {
  local target="$1" line
  local list
  list="$(dirname "${BASH_SOURCE[0]}")/binaryen-features.txt"
  [[ -f "$list" ]] || { echo "netwasm_binaryen_features: $list is missing" >&2; return 1; }
  while IFS= read -r line; do
    case "$line" in
      ''|'#'*) ;;
      wasm32\ *|wasm64\ *) [[ "${line%% *}" == "$target" ]] && echo "${line#* }" ;;
      *) echo "$line" ;;
    esac
  done < "$list"
}

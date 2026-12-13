#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

# Copies a suite's dotnet/runtime tests from a runtime checkout and regenerates its TUnit tests
# (tests/libraries/Common/Upstream/README.md).
#   eng/sync-upstream-tests.sh <suite-directory> <runtime-checkout> [--update]
#   eng/sync-upstream-tests.sh --generate <suite-directory>

set -euo pipefail

REPOSITORY_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
TOOL="${REPOSITORY_ROOT}/tools/NetWasm.UpstreamTests/NetWasm.UpstreamTests.csproj"

if [[ "${1:-}" == --generate ]]; then
  [[ $# -eq 2 ]] || { echo "usage: $0 --generate <suite-directory>" >&2; exit 2; }
  exec dotnet run --project "${TOOL}" -c Release -- generate "$2"
fi

[[ $# -eq 2 || ( $# -eq 3 && "$3" == --update ) ]] || { echo "usage: $0 <suite-directory> <runtime-checkout> [--update]" >&2; exit 2; }
exec dotnet run --project "${TOOL}" -c Release -- sync "$@"

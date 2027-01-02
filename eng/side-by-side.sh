#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

# Runs commands side by side, up to side_by_side_limit at once; a script sources it. It keeps to bash 3.2, which macOS
# ships and which has no wait -n.
side_by_side_limit=1
side_by_side_processes=()

# Starts a command, a function included, in a subshell of its own, once fewer than the limit run.
start_side_by_side() {
  while [[ "$(jobs -pr | wc -l)" -ge "${side_by_side_limit}" ]]; do sleep 0.05; done
  "$@" < /dev/null &
  side_by_side_processes+=("$!")
}

# Waits for every command started since the last call, and returns the status of the first that failed.
finish_side_by_side() {
  local process status first=0
  for process in ${side_by_side_processes[@]+"${side_by_side_processes[@]}"}; do
    status=0
    wait "${process}" || status=$?
    if [[ "${first}" -eq 0 ]]; then first="${status}"; fi
  done
  side_by_side_processes=()
  return "${first}"
}

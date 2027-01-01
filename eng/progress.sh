#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

# Says how far a long CI step is; a script sources it. Each part is announced with its number and how many there are,
# says every minute that it still runs, and gives its time when it ends. On GitHub the times also become a table on the
# run's page. It keeps to bash 3.2, which macOS ships.
#
#   source eng/progress.sh
#   progress_start "Build the packages" 3      # a title, and how many parts follow
#   progress "Restore"                         # ends the part before it
#   progress_end                               # in the trap a script has already; without one, it ends by itself
progress_total=0
progress_number=0
progress_part=""
progress_ticker=""
progress_began=0
progress_seconds="${NETWASM_PROGRESS_SECONDS:-60}"

progress_time() { printf '%dm%02ds' "$(( $1 / 60 ))" "$(( $1 % 60 ))"; }

progress_start() {
  progress_total="$2"
  progress_first="${SECONDS}"
  if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
    printf '### %s\n\n| Part | Time | Result |\n|---|---:|---|\n' "$1" >> "${GITHUB_STEP_SUMMARY}" || true
  fi
  if [[ -z "$(trap -p EXIT)" ]]; then trap 'progress_end "$?"' EXIT; fi
}

# Ends the part that runs, with the result it is given.
progress_finish() {
  [[ -n "${progress_part}" ]] || return 0
  if [[ -n "${progress_ticker}" ]]; then
    kill "${progress_ticker}" 2>/dev/null || true
    progress_ticker=""
  fi
  local taken
  taken="$(progress_time "$(( SECONDS - progress_began ))")"
  echo "[${progress_number}/${progress_total}] ${progress_part}: $1 after ${taken}"
  if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
    printf '| %s | %s | %s |\n' "${progress_part}" "${taken}" "$1" >> "${GITHUB_STEP_SUMMARY}" || true
  fi
  progress_part=""
}

progress() {
  progress_finish "done"
  progress_number="$(( progress_number + 1 ))"
  progress_part="$1"
  progress_began="${SECONDS}"
  echo "[${progress_number}/${progress_total}] ${progress_part} ($(progress_time "$(( SECONDS - progress_first ))") so far)"
  # Its sleep holds no output open, which whoever reads the script's output would wait for.
  # The ticker ends itself when the script is gone, and is no job of the script, which may wait for its own.
  (
    waited=0
    while sleep "${progress_seconds}" < /dev/null > /dev/null 2>&1 && kill -0 "$$" 2>/dev/null; do
      waited="$(( waited + progress_seconds ))"
      echo "[${progress_number}/${progress_total}] ${progress_part}: still running, $(progress_time "${waited}")"
    done
  ) &
  progress_ticker="$!"
  disown "${progress_ticker}" 2>/dev/null || true
}

progress_end() {
  # Only the script itself ends a part. A ticker that is stopped right after its start still has the script's trap, and
  # would end the same part again. The parent of a new process tells them apart: $$ is the script's number in both, and
  # the bash of macOS has no BASHPID.
  [[ "$(exec bash -c 'echo "$PPID"')" == "$$" ]] || return 0
  if [[ "${1:-0}" -eq 0 ]]; then progress_finish "done"; else progress_finish "FAILED"; fi
}

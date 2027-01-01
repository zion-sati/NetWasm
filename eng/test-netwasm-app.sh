#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

# Runs NetWasm.App's suites (tests/libraries) against a package feed that holds
# NetWasm.Sdk, NetWasm.App.Ref and NetWasm.App.Runtime at <version>, such as
# eng/build-packages.sh builds, and the host tools package at <version> (built by
# eng/build-host-tools-package.py). Each TUnit project runs on
# desktop .NET 11, the oracle, and on net10.0-netwasm (wasm32, SDK defaults) in Debug
# and Release; each desktop xUnit project runs on .NET 11. The suites are SDK
# consumers: they restore NetWasm.Sdk and NetWasm.App from the feed and the
# previous TUnit release from nuget.org. The committed HEAD is tested, in a
# disposable worktree.
set -euo pipefail

usage() {
  echo "usage: eng/test-netwasm-app.sh <package-directory> <version> [--lane desktop|netwasm] [--project NAME]... [--shard INDEX/COUNT] [--parallel PROJECTS] [--log-directory ABSOLUTE_NEW_DIRECTORY]" >&2
  exit 2
}

[[ "$#" -ge 2 ]] || usage
repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
[[ -d "$1" ]] || { echo "Package directory does not exist: $1" >&2; exit 2; }
package_root="$(cd "$1" && pwd -P)"
version="$2"
shift 2
lanes=(desktop netwasm)
selected=()
source "$(dirname "${BASH_SOURCE[0]}")/side-by-side.sh"
shard_index=1
shard_count=1
log_directory=""
while [[ "$#" -gt 0 ]]; do
  case "$1" in
    --lane)
      [[ "$#" -ge 2 && "$2" =~ ^(desktop|netwasm)$ ]] || usage
      lanes=("$2")
      shift 2
      ;;
    --project)
      [[ "$#" -ge 2 && -n "$2" ]] || usage
      selected+=("$2")
      shift 2
      ;;
    --parallel)
      [[ "$#" -ge 2 && "$2" =~ ^[1-9][0-9]*$ ]] || usage
      side_by_side_limit="$2"
      shift 2
      ;;
    --shard)
      # Shard INDEX of COUNT (from 1) takes every COUNT-th of the selected suites in name order, from the INDEX-th.
      [[ "$#" -ge 2 && "$2" =~ ^([1-9][0-9]*)/([1-9][0-9]*)$ ]] || usage
      shard_index="${BASH_REMATCH[1]}"
      shard_count="${BASH_REMATCH[2]}"
      [[ "${shard_index}" -le "${shard_count}" ]] || usage
      shift 2
      ;;
    --log-directory)
      [[ "$#" -ge 2 && "$2" = /* ]] || { echo "--log-directory requires an absolute path" >&2; exit 2; }
      log_directory="$2"
      shift 2
      ;;
    *)
      usage
      ;;
  esac
done

for command in dotnet git python3; do
  command -v "${command}" >/dev/null 2>&1 || { echo "Missing required command: ${command}" >&2; exit 2; }
done
for package_id in NetWasm.Sdk NetWasm.App.Ref NetWasm.App.Runtime; do
  [[ -f "${package_root}/${package_id}.${version}.nupkg" ]] || {
    echo "The feed has no ${package_id} ${version}: ${package_root}" >&2
    exit 2
  }
done
# The SDK at <version> compiles with the host tools of the same version (eng/build-host-tools-package.py).
compgen -G "${package_root}/NetWasm.HostTools.*.${version}.nupkg" >/dev/null || {
  echo "The feed has no NetWasm.HostTools.<rid> ${version}: ${package_root}" >&2
  exit 2
}
if [[ -z "${log_directory}" ]]; then
  log_directory="${repository_root}/artifacts/netwasm-app-tests/$(date -u +%Y%m%dT%H%M%SZ)"
fi
[[ ! -e "${log_directory}" ]] || { echo "Refusing to reuse a log directory: ${log_directory}" >&2; exit 2; }
mkdir -p "${log_directory}"

test_root="$(mktemp -d "${TMPDIR:-/tmp}/netwasm-app-tests.XXXXXX")"
test_root="$(cd "${test_root}" && pwd -P)"
source_root="${test_root}/source"
# NETWASM_APP_TESTS_KEEP=1 keeps the run's packages and each lane's build outputs for diagnosis; the source worktree
# is still removed.
cleanup() {
  if [[ -d "${source_root}" ]]; then
    git -C "${repository_root}" worktree remove --force "${source_root}" >/dev/null 2>&1 || true
  fi
  if [[ -n "${NETWASM_APP_TESTS_KEEP:-}" ]]; then
    echo "Kept: ${test_root}"
  else
    rm -rf "${test_root}"
  fi
}
trap cleanup EXIT

git -C "${repository_root}" rev-parse HEAD > "${log_directory}/source-head.txt"
git -C "${repository_root}" worktree add --quiet --detach "${source_root}" "$(< "${log_directory}/source-head.txt")"
python3 -B "${source_root}/eng/project-release-version.py" \
  --source-root "${source_root}" \
  --version "${version}" \
  --receipt "${log_directory}/release-version-projection.json" >/dev/null

xml_escape() {
  printf '%s' "$1" | sed -e 's/&/\&amp;/g' -e 's/"/\&quot;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g'
}
nuget_config="${test_root}/NuGet.Config"
printf '%s\n' \
  '<?xml version="1.0" encoding="utf-8"?>' \
  '<configuration>' \
  '  <packageSources>' \
  '    <clear />' \
  "    <add key=\"candidate\" value=\"$(xml_escape "${package_root}")\" />" \
  '    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />' \
  '  </packageSources>' \
  '</configuration>' > "${nuget_config}"
export NUGET_PACKAGES="${test_root}/packages"
export DOTNET_CLI_TELEMETRY_OPTOUT=1

# The SDK resolver takes NetWasm.Sdk from the package cache, so restore it once first.
seed_project="${test_root}/seed/SeedSdk.csproj"
mkdir -p "$(dirname "${seed_project}")"
printf '%s\n' \
  '<Project Sdk="Microsoft.NET.Sdk">' \
  '  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>' \
  "  <ItemGroup><PackageReference Include=\"NetWasm.Sdk\" Version=\"[${version}]\" PrivateAssets=\"all\" /></ItemGroup>" \
  '</Project>' > "${seed_project}"
dotnet restore "${seed_project}" --configfile "${nuget_config}" --disable-build-servers --nologo \
  > "${log_directory}/seed.log" 2>&1 || { echo "Restoring NetWasm.Sdk ${version} failed; see ${log_directory}/seed.log" >&2; exit 1; }

tunit_projects=()
desktop_projects=()
position=0
while IFS= read -r project; do
  name="$(basename "${project}" .csproj)"
  if [[ "${#selected[@]}" -gt 0 ]] && ! printf '%s\n' "${selected[@]}" | grep -qxF "${name}"; then
    continue
  fi
  position=$(( position + 1 ))
  [[ $(( (position - 1) % shard_count + 1 )) -eq "${shard_index}" ]] || continue
  if grep -q 'Sdk="NetWasm.Sdk"' "${source_root}/${project}"; then
    tunit_projects+=("${project}")
  else
    desktop_projects+=("${project}")
  fi
done < <(cd "${source_root}" && ls tests/libraries/*/*.csproj | LC_ALL=C sort)
[[ "$(( ${#tunit_projects[@]} + ${#desktop_projects[@]} ))" -gt 0 ]] || { echo "No suite matched." >&2; exit 2; }

failed=0
expected=0
results="${test_root}/results"
mkdir "${results}"
# Runs one lane of one project, with its own artifacts so lanes never share outputs, and writes its result to a file,
# since projects run side by side in processes of their own. The script keeps to bash 3.2, which macOS ships.
run_lane() {
  local project="$1" lane="$2"
  shift 2
  local name began="${SECONDS}"
  name="$(basename "${project}" .csproj)"
  local log="${log_directory}/${name}.${lane}.log"
  local artifacts="${test_root}/artifacts/${name}/${lane}"
  local status=0
  (
    cd "${source_root}"
    dotnet restore "${project}" --configfile "${nuget_config}" --disable-build-servers --nologo \
      -p:UseArtifactsOutput=true -p:ArtifactsPath="${artifacts}"
    "$@" -p:UseArtifactsOutput=true -p:ArtifactsPath="${artifacts}"
  ) > "${log}" 2>&1 || status=$?
  local result="PASS ${name} ${lane}"
  if [[ "${status}" -ne 0 ]]; then
    result="FAIL ${name} ${lane} (exit ${status}, ${log})"
  fi
  echo "${result}" > "${results}/${name}.${lane}"
  # Counted from the files, since other lanes end in processes of their own.
  echo "[$(ls "${results}" | wc -l | tr -d ' ')/${expected}] ${result} after $(( SECONDS - began )) s"
  # The log stays on the machine that ran the suite, so its reason goes to the output.
  if [[ "${status}" -ne 0 ]]; then
    { grep -E 'error [A-Z]+[0-9]+:|^failed ' "${log}" || tail -n 20 "${log}"; } | sort -u | head -n 20
  fi
  [[ -n "${NETWASM_APP_TESTS_KEEP:-}" ]] || rm -rf "${artifacts}"
}

# One project's lanes run in turn: they are the same tests, which may use the same names on the machine.
run_tunit_project() {
  local project="$1" lane configuration
  for lane in "${lanes[@]}"; do
    if [[ "${lane}" == desktop ]]; then
      run_lane "${project}" desktop-net11.0 \
        dotnet run --project "${project}" --framework net11.0 --configuration Release \
          --no-restore --no-launch-profile --disable-build-servers
    else
      for configuration in Debug Release; do
        run_lane "${project}" "net10.0-netwasm-${configuration}" \
          dotnet test "${project}" --framework net10.0-netwasm --configuration "${configuration}" \
            --no-restore --disable-build-servers --nologo
      done
    fi
  done
}

# Counted before the first starts, so each can say how many there are.
for lane in "${lanes[@]}"; do
  if [[ "${lane}" == desktop ]]; then
    expected=$(( expected + ${#tunit_projects[@]} + ${#desktop_projects[@]} ))
  else
    expected=$(( expected + 2 * ${#tunit_projects[@]} ))
  fi
done
for project in ${tunit_projects[@]+"${tunit_projects[@]}"}; do
  start_side_by_side run_tunit_project "${project}"
done
if printf '%s\n' "${lanes[@]}" | grep -qx desktop; then
  for project in ${desktop_projects[@]+"${desktop_projects[@]}"}; do
    start_side_by_side run_lane "${project}" desktop-net11.0 \
      dotnet test "${project}" --configuration Release --no-restore --disable-build-servers --nologo
  done
fi
finish_side_by_side || failed=1

find "${results}" -type f -exec cat {} + | LC_ALL=C sort > "${log_directory}/summary.txt"
if grep -q '^FAIL ' "${log_directory}/summary.txt"; then failed=1; fi
finished="$(grep -c '' "${log_directory}/summary.txt" || true)"
if [[ "${finished}" -ne "${expected}" ]]; then
  echo "${finished} of ${expected} lanes ended with a result." >&2
  failed=1
fi
echo "Logs: ${log_directory}"
exit "${failed}"

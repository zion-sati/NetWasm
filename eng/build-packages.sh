#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

set -euo pipefail

REPOSITORY_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
# shellcheck source=progress.sh
source "${REPOSITORY_ROOT}/eng/progress.sh"
OUTPUT_DIR="${REPOSITORY_ROOT}/artifacts/packages"
RELEASE_VERSION="$(tr -d '[:space:]' < "${REPOSITORY_ROOT}/eng/NetWasm.ReleaseVersion.txt")"
output_was_set=false
while [[ $# -gt 0 ]]; do
  case "$1" in
    --output)
      [[ $# -ge 2 ]] || { echo "--output requires a directory." >&2; exit 2; }
      OUTPUT_DIR="$2"
      output_was_set=true
      shift 2
      ;;
    --version)
      [[ $# -ge 2 ]] || { echo "--version requires a value." >&2; exit 2; }
      RELEASE_VERSION="$2"
      shift 2
      ;;
    --help|-h)
      echo "Usage: $0 [--version VERSION] [--output DIRECTORY] [DIRECTORY]"
      exit 0
      ;;
    --*)
      echo "Unknown option: $1" >&2
      exit 2
      ;;
    *)
      if [[ "${output_was_set}" == true ]]; then
        echo "Package output was specified more than once." >&2
        exit 2
      fi
      OUTPUT_DIR="$1"
      output_was_set=true
      shift
      ;;
  esac
done
mkdir -p "${OUTPUT_DIR}"
OUTPUT_DIR="$(cd "${OUTPUT_DIR}" && pwd -P)"

case "${OUTPUT_DIR}" in
  "${REPOSITORY_ROOT}/artifacts"|"${REPOSITORY_ROOT}/artifacts"/*)
    ;;
  "${REPOSITORY_ROOT}"|"${REPOSITORY_ROOT}"/*)
    echo "Package output inside the repository must stay under artifacts/: ${OUTPUT_DIR}" >&2
    exit 2
    ;;
esac

# Everything the build reaches, checked before it starts: the runtime and NetWasm.App.Runtime's compression and
# crypto archives are built with the pinned Emscripten minutes in.
emsdk="${NETWASM_EMSDK_ROOT:-${EMSDK:-}}"
if [[ -z "${emsdk}" || ! -x "${emsdk}/upstream/emscripten/emcc" ]]; then
  echo "Missing Emscripten: set NETWASM_EMSDK_ROOT to the pinned emsdk installation and source its emsdk_env.sh." >&2
  exit 2
fi
export NETWASM_EMSDK_ROOT="${emsdk}"
for command in dotnet git node python3 emcc cmake ninja make perl curl; do
  command -v "${command}" >/dev/null 2>&1 || {
    echo "Missing required command: ${command}" >&2
    exit 2
  }
done

[[ "$(git -C "${REPOSITORY_ROOT}" rev-parse --is-inside-work-tree 2>/dev/null || true)" == "true" ]] || {
    echo "Package construction requires a Git checkout." >&2
    exit 2
}
[[ -z "$(git -C "${REPOSITORY_ROOT}" status --porcelain=v1)" ]] || {
  echo "Package construction requires a clean checkout." >&2
  exit 2
}

find "${OUTPUT_DIR}" -maxdepth 1 -type f \
  \( -name 'NetWasm.*.nupkg' -o -name 'NetWasm.*.snupkg' \) -delete

build_root="$(mktemp -d "${TMPDIR:-/tmp}/netwasm-core-packages.XXXXXX")"
build_root="$(cd "${build_root}" && pwd -P)"
source_root="${build_root}/source"
native_libraries=""
cleanup() {
  progress_end "$1"
  # They write into the directories removed here.
  if [[ -n "${native_libraries}" ]]; then wait "${native_libraries}" || true; fi
  if [[ -d "${source_root}" ]]; then
    git -C "${REPOSITORY_ROOT}" worktree remove --force "${source_root}" >/dev/null 2>&1 || true
  fi
  rm -rf "${build_root}"
}
trap 'cleanup "$?"' EXIT
progress_start "Build the packages" 6

asset_root="${build_root}/toolchain-assets"
repository_commit="$(git -C "${REPOSITORY_ROOT}" rev-parse HEAD)"
git -C "${REPOSITORY_ROOT}" worktree add --quiet --detach "${source_root}" "${repository_commit}"
python3 "${source_root}/eng/project-release-version.py" \
  --source-root "${source_root}" \
  --version "${RELEASE_VERSION}" \
  --receipt "${OUTPUT_DIR}/NetWasm.release-version-projection.json"
progress "Start the native libraries and regenerate the runtime pack"
# The build below finds them ready.
bash "${source_root}/eng/build-app-native-libraries.sh" &
native_libraries=$!
bash "${source_root}/src/NetWasm.Runtime.Pack/tools/regenerate-runtime-pack.sh" \
  --allow-emscripten
# global.json discovery follows the process working directory, not an absolute
# project argument. Anchor every dotnet invocation to the detached source.
cd "${source_root}"
export SOURCE_DATE_EPOCH="${SOURCE_DATE_EPOCH:-$(git -C "${source_root}" show -s --format='%ct' HEAD)}"
export NUGET_PACKAGES="${NUGET_PACKAGES:-${build_root}/packages}"

progress "Restore and clean"
dotnet restore "${source_root}/NetWasm.slnx" \
  --disable-build-servers \
  --nologo
# The detached worktree isolates source and ignored bin/obj state from the
# caller's checkout. Restore first so Clean resolves analyzers from this run's
# immutable package cache, then clear Release outputs before compiling anything
# that will enter an archive. The native libraries above are not among those
# outputs: Clean removes only what an earlier build recorded.
dotnet clean "${source_root}/NetWasm.slnx" \
  -c Release \
  --disable-build-servers \
  --nologo

progress "Fetch the toolchain and wait for the native libraries"
"${source_root}/eng/stage-toolchain-assets.sh" \
  --output "${asset_root}" \
  --cache "${NETWASM_TOOLCHAIN_CACHE:-${build_root}/toolchain-cache}"

jco_root="${asset_root}/jco/payload"
binaryen_root="${asset_root}/binaryen/payload"
bundler_root="${asset_root}/bundler/payload"
wasm_tools_root="${asset_root}/wasm-tools/payload"

# The packages hold nothing of the test projects, which CI builds and runs in its test jobs: the build here leaves them
# out, by a filter of the same solution, so every other project keeps its solution configuration.
package_solution="${build_root}/packages.slnf"
python3 "${source_root}/eng/create-package-solution-filter.py" \
  "${source_root}/NetWasm.slnx" "${package_solution}"
wait "${native_libraries}"
progress "Build the projects"
dotnet build "${package_solution}" \
  -c Release \
  --no-restore \
  --disable-build-servers \
  --nologo

projects=(
  src/NetWasm.Compiler.Browser/NetWasm.Compiler.Browser.csproj
  src/NetWasm.Compiler.Tasks/NetWasm.Compiler.Tasks.csproj
  tools/NetWasm.Wit.Bindings/NetWasm.Wit.Bindings.csproj
  src/NetWasm.Hosting/NetWasm.Hosting.csproj
  src/NetWasm.Hosting.Build/NetWasm.Hosting.Build.csproj
  src/NetWasm.App.Ref/NetWasm.App.Ref.csproj
  src/NetWasm.App.Runtime/NetWasm.App.Runtime.csproj
  src/NetWasm.Ref/NetWasm.Ref.csproj
  src/NetWasm.Runtime.Pack/NetWasm.Runtime.Pack.csproj
  src/NetWasm.Runtime.Wasm32/NetWasm.Runtime.Wasm32.csproj
  src/NetWasm.Runtime.Wasm64/NetWasm.Runtime.Wasm64.csproj
  src/NetWasm.Toolchain/NetWasm.Toolchain.csproj
  src/NetWasm.Sdk/NetWasm.Sdk.csproj
  src/NetWasm.Testing.VSTest/NetWasm.Testing.VSTest.csproj
  src/NetWasm.Templates/NetWasm.Templates.csproj
)

progress "Pack ${#projects[@]} projects"
for project in "${projects[@]}"; do
  dotnet pack "${source_root}/${project}" \
    -c Release \
    --no-restore \
    --disable-build-servers \
    --nologo \
    -o "${OUTPUT_DIR}" \
    -p:ContinuousIntegrationBuild=true \
    -p:RepositoryCommit="${repository_commit}" \
    -p:NetWasmSdkProvenanceSourceRevision="${repository_commit}" \
    -p:NetWasmToolchainBinaryenRoot="${binaryen_root}" \
    -p:NetWasmToolchainJcoAssetRoot="${jco_root}" \
    -p:NetWasmToolchainBundlerAssetRoot="${bundler_root}" \
    -p:NetWasmToolchainWasmToolsAssetRoot="${wasm_tools_root}"
done

progress "Verify the packages"
expected_count="$(python3 -c 'import json,sys; packages=json.load(open(sys.argv[1], encoding="utf-8"))["packages"]; print(sum(not item.startswith("NetWasm.HostTools.") for item in packages))' "${source_root}/eng/release-manifest.json")"
package_count="$(find "${OUTPUT_DIR}" -maxdepth 1 -type f -name 'NetWasm.*.nupkg' | wc -l | tr -d ' ')"
if [[ "${package_count}" -ne "${expected_count}" ]]; then
  echo "Expected exactly ${expected_count} NetWasm neutral packages, found ${package_count}." >&2
  exit 1
fi

python3 "${source_root}/eng/verify-runtime-pack-package.py" \
  --package "${OUTPUT_DIR}/NetWasm.Runtime.Pack.${RELEASE_VERSION}.nupkg" \
  --pins-root "${source_root}" \
  --version "${RELEASE_VERSION}"

python3 "${source_root}/eng/verify-compiler-tasks-package.py" \
  --package "${OUTPUT_DIR}/NetWasm.Compiler.Tasks.${RELEASE_VERSION}.nupkg"

printf 'Built %s NetWasm neutral packages at %s in %s\n' "${expected_count}" "${RELEASE_VERSION}" "${OUTPUT_DIR}"

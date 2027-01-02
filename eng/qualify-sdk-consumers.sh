#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

set -euo pipefail

if [[ "$#" -lt 2 ]]; then
  echo "usage: eng/qualify-sdk-consumers.sh <package-directory> <version> [--host-tools-version VERSION] [--sdk-evaluation-output PATH --producer-manifest PATH --asset-receipt-output PATH] [--artifact-directory ABSOLUTE_NEW_DIRECTORY] [--skip-test-consumers|--skip-tunit-consumer] [--collector-canary|--test-collectors]" >&2
  exit 2
fi

source_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
package_root="$(cd "$1" && pwd -P)"
version="$2"
shift 2
host_tools_version="$version"
skip_test_consumers=false
skip_tunit_consumer=false
collector_canary=false
test_collectors=false
sdk_evaluation_output=""
producer_manifest=""
asset_receipt_output=""
artifact_directory=""
while [[ "$#" -gt 0 ]]; do
  case "$1" in
    --test-collectors)
      test_collectors=true
      shift
      ;;
    --collector-canary)
      collector_canary=true
      shift
      ;;
    --artifact-directory)
      [[ "$#" -ge 2 && -n "$2" ]] || { echo "--artifact-directory requires a path" >&2; exit 2; }
      [[ -z "$artifact_directory" ]] || { echo "--artifact-directory may only be specified once" >&2; exit 2; }
      artifact_directory="$2"
      shift 2
      ;;
    --host-tools-version)
      [[ "$#" -ge 2 ]] || { echo "--host-tools-version requires a version" >&2; exit 2; }
      host_tools_version="$2"
      shift 2
      ;;
    --skip-test-consumers)
      skip_test_consumers=true
      shift
      ;;
    # The TUnit consumer needs a released NetWasm.TUnit; the generic VSTest
    # consumer needs only these packages, so CI keeps it on every host.
    --skip-tunit-consumer)
      skip_tunit_consumer=true
      shift
      ;;
    --sdk-evaluation-output)
      [[ "$#" -ge 2 ]] || { echo "--sdk-evaluation-output requires a path" >&2; exit 2; }
      sdk_evaluation_output="$2"
      shift 2
      ;;
    --producer-manifest)
      [[ "$#" -ge 2 ]] || { echo "--producer-manifest requires a path" >&2; exit 2; }
      producer_manifest="$2"
      shift 2
      ;;
    --asset-receipt-output)
      [[ "$#" -ge 2 ]] || { echo "--asset-receipt-output requires a path" >&2; exit 2; }
      asset_receipt_output="$2"
      shift 2
      ;;
    *)
      echo "Unknown option: $1" >&2
      exit 2
      ;;
  esac
done
if [[ "$test_collectors" == true ]]; then
  [[ "$collector_canary" == false && "$skip_test_consumers" == false && "$skip_tunit_consumer" == false \
    && -n "$producer_manifest" ]] || {
    echo "Test-collector qualification requires a producer manifest and cannot skip tests or run the app canary." >&2
    exit 2
  }
fi
# Every consumer pins this SDK (global.json), and the size canary is checked against it.
[[ -n "${NETWASM_QUALIFY_SDK_VERSION:-}" ]] || {
  echo "Set NETWASM_QUALIFY_SDK_VERSION to the .NET SDK to qualify (eng/csharp15-toolchain.json: sdk10MinimumVersion or sdk11Version)." >&2
  exit 2
}
if [[ -n "$artifact_directory" ]]; then
  [[ "$artifact_directory" = /* ]] || { echo "Artifact directory must be absolute." >&2; exit 2; }
  [[ ! -e "$artifact_directory" && ! -L "$artifact_directory" ]] || {
    echo "Refusing to reuse an existing artifact directory." >&2
    exit 2
  }
  # Claim this fresh run before creating receipt parent directories inside it.
  mkdir "$artifact_directory"
fi
if [[ -n "$sdk_evaluation_output" ]]; then
  mkdir -p "$(dirname "$sdk_evaluation_output")"
  sdk_evaluation_output="$(cd "$(dirname "$sdk_evaluation_output")" && pwd -P)/$(basename "$sdk_evaluation_output")"
fi
if [[ -n "$producer_manifest" || -n "$asset_receipt_output" ]]; then
  [[ -n "$producer_manifest" && -n "$asset_receipt_output" && -n "$sdk_evaluation_output" ]] || {
    echo "Asset receipt output requires SDK evaluation output and a producer manifest." >&2
    exit 2
  }
  producer_manifest="$(cd "$(dirname "$producer_manifest")" && pwd -P)/$(basename "$producer_manifest")"
  [[ -f "$producer_manifest" ]] || { echo "Producer manifest does not exist." >&2; exit 2; }
  mkdir -p "$(dirname "$asset_receipt_output")"
  asset_receipt_output="$(cd "$(dirname "$asset_receipt_output")" && pwd -P)/$(basename "$asset_receipt_output")"
fi
if [[ "$test_collectors" == true ]]; then
  python3 - "$source_root" "$producer_manifest" "$version" <<'PY'
import hashlib
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path
source, manifest_path, version = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3]
manifest = json.loads(manifest_path.read_text())
assert manifest['candidateVersion'] == version
with tempfile.TemporaryDirectory(prefix='netwasm-test-inputs-') as temporary:
    env = dict(os.environ, GIT_INDEX_FILE=str(Path(temporary) / 'index'))
    for command in [
        ['read-tree', manifest['repositoryCommit']],
        ['add', '-A', '--', 'src', 'eng', 'tools', 'scripts'],
        ['diff', '--cached', '--quiet', manifest['repositoryCommit'], '--',
         'src', 'eng', 'tools', 'scripts', ':(exclude)eng/qualify-sdk-consumers.sh'],
    ]:
        subprocess.run(['git', '-C', str(source), *command], env=env, check=True)
for package in manifest['packages']:
    path = manifest_path.parent / f"{package['id']}.{package['version']}.nupkg"
    assert hashlib.sha256(path.read_bytes()).hexdigest() == package['sha256']
PY
fi
if [[ -n "$artifact_directory" ]]; then
  work_root="$(cd "$artifact_directory" && pwd -P)"
else
  work_root="$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/netwasm-runtime-host.XXXXXX")"
fi
finish_qualification() {
  local result=$?
  if [[ "$result" != 0 || -n "$artifact_directory" ]]; then
    printf 'Qualification artifacts retained: %s\n' "$work_root" >&2
  else
    rm -rf "$work_root"
  fi
  return "$result"
}
trap finish_qualification EXIT
consumer_root="$work_root/consumer with spaces"
app_root="$consumer_root/app"
app_project="$app_root/NetWasmApp.csproj"
package_cache_root="$consumer_root/packages"
mkdir -p "$package_cache_root"

run_log() {
  local log_path="$1" began="$SECONDS"
  shift
  if ! "$@" > "$log_path" 2>&1; then
    echo "Qualification stage failed: $(basename "$log_path" .log)" >&2
    cat "$log_path" >&2
    return 1
  fi
  echo "$(basename "$log_path" .log): done after $(( SECONDS - began )) s ($(( SECONDS / 60 )) min so far)"
}

assert_log_contains() {
  local log_path="$1"
  local expected="$2"
  if ! grep -Fq "$expected" "$log_path"; then
    cat "$log_path" >&2
    echo "Expected log to contain: $expected" >&2
    return 1
  fi
}

expect_failure_contains() {
  local log_path="$1"
  local expected="$2"
  shift 2
  if "$@" > "$log_path" 2>&1; then
    cat "$log_path" >&2
    echo "The expected failure did not occur: $expected" >&2
    return 1
  fi
  assert_log_contains "$log_path" "$expected"
}

assert_run_42() {
  local log_path="$1"
  shift
  run_log "$log_path" dotnet run "$@"
  local actual
  actual="$(tr -d '\r' < "$log_path" | tail -n 1)"
  if [[ "$actual" != 42 ]]; then
    echo "Qualification stage failed: $(basename "$log_path" .log)" >&2
    cat "$log_path" >&2
    echo "Expected application stdout to end with 42; received: $actual" >&2
    return 1
  fi
}

check_test_payload() {
  python3 - "$test_root" "$test_log_root" "$1" "$2" <<'PY'
import hashlib
import json
import shutil
import sys
from pathlib import Path
project, logs, action = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3]
records = {'RuntimeHostTests.netwasm.request.json', 'RuntimeHostTests.netwasm.result.json',
           'RuntimeHostTests.netwasm.execution.json'}
payload = {str(p.relative_to(project)): hashlib.sha256(p.read_bytes()).hexdigest()
           for p in (project / 'bin').rglob('*') if p.is_file() and p.name not in records}
assert payload and any(p.endswith('.wasm') for p in payload)
receipt = logs / (sys.argv[4] + '-payload.json')
if action == 'snapshot':
    receipt.write_text(json.dumps(payload))
    shutil.copytree(project / 'bin', logs / (sys.argv[4] + '-artifacts') / 'bin',
                    ignore=lambda directory, names: [name for name in names if name in records])
else:
    assert payload == json.loads(receipt.read_text()), 'Test payload changed during metadata or no-build execution'
PY
}

check_test_counts() {
  python3 - "$1" "$2" <<'PY'
import re
import sys
from pathlib import Path
pairs = re.findall(r'\b(Failed|Passed|Skipped|Total):\s*(\d+)', Path(sys.argv[1]).read_text())
assert len(pairs) == 4 and len(dict(pairs)) == 4
actual = {name: int(value) for name, value in pairs}
failure = sys.argv[2] == 'failing'
assert actual == {'Failed': int(failure), 'Passed': int(not failure), 'Skipped': 0, 'Total': 1}
PY
}

dotnet_package_root="$package_root"
dotnet_work_root="$work_root"
dotnet_package_cache_root="$package_cache_root"
if command -v cygpath >/dev/null 2>&1; then
  dotnet_package_root="$(cygpath -w "$package_root")"
  dotnet_work_root="$(cygpath -w "$work_root")"
  dotnet_package_cache_root="$(cygpath -w "$package_cache_root")"
fi

cat > "$work_root/NuGet.Config" <<EOF
<configuration>
  <packageSources>
    <clear />
    <add key="candidate" value="$dotnet_package_root" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
  </packageSources>
</configuration>
EOF

export NUGET_PACKAGES="$dotnet_package_cache_root"
export DOTNET_CLI_HOME="$dotnet_work_root/dotnet-home"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_CLI_UI_LANGUAGE=en-US

if [[ -n "${NETWASM_QUALIFY_DOTNET_ROOT:-}" ]]; then
  isolated_root="$(cd "$NETWASM_QUALIFY_DOTNET_ROOT" && pwd -P)"
  expected_dotnet="$isolated_root/dotnet"
  [[ -f "$expected_dotnet" ]] || expected_dotnet="$isolated_root/dotnet.exe"
  expected_dotnet="$(realpath "$expected_dotnet")"
  actual_dotnet="$(realpath "$(command -v dotnet)")"
  [[ "$actual_dotnet" == "$expected_dotnet" ]] || {
    echo "Qualification did not select the isolated dotnet host." >&2
    exit 1
  }
  [[ "$(dotnet --list-sdks | wc -l | tr -d ' ')" == 1 ]] || {
    echo "Qualification dotnet root contains more than one SDK." >&2
    exit 1
  }
  expected_major="${NETWASM_QUALIFY_SDK_VERSION%%.*}"
  if dotnet --list-runtimes | awk '{ print $2 }' | cut -d. -f1 | grep -Fvxq "$expected_major"; then
    echo "Qualification dotnet root contains another runtime major." >&2
    exit 1
  fi
fi

unset EMSDK EMSDK_ROOT EMSDK_NODE NETWASM_EMSDK_ROOT
unset NETWASM_NODE_PATH NETWASM_WASM_LD_PATH
unset NETWASM_WASM_OPT_PATH NETWASM_WASM_MERGE_PATH

cat > "$work_root/global.json" <<EOF
{
  "sdk": {
    "version": "$NETWASM_QUALIFY_SDK_VERSION",
    "rollForward": "disable",
    "allowPrerelease": true
  }
}
EOF
cd "$work_root"
run_log "$work_root/template-install.log" \
  dotnet new install "$dotnet_package_root/NetWasm.Templates.$version.nupkg" \
    --nuget-source "$dotnet_package_root" --force
run_log "$work_root/app-create.log" \
  dotnet new netwasm-app -n NetWasmApp -o "$app_root"
# Templates leave SDK selection to the user's dotnet; pin the qualified SDK.
if [[ -e "$app_root/global.json" ]]; then
  echo "The template SDK selection has changed; minimum-SDK qualification needs review" >&2
  exit 1
fi
printf '{\n  "sdk": {\n    "version": "%s",\n    "rollForward": "disable"\n  }\n}\n' \
  "$NETWASM_QUALIFY_SDK_VERSION" > "$app_root/global.json"
# Every fixture below that stands for a new project targets what the template creates. Read from the project file,
# not MSBuild, so nothing prepares the project before its first run.
app_target_framework="$(python3 - "$app_project" <<'PY'
import sys
import xml.etree.ElementTree as ET
frameworks = [element.text for element in ET.parse(sys.argv[1]).getroot().iter('TargetFramework')]
if len(frameworks) != 1 or not frameworks[0]:
    raise SystemExit('The application template must set one TargetFramework.')
print(frameworks[0])
PY
)"

# The .NET CLI selects global.json from its working directory, even when a
# project path points elsewhere. Keep every consumer command in the fixture.
cd "$app_root"
actual_sdk="$(dotnet --version)"
if [[ "$actual_sdk" != "$NETWASM_QUALIFY_SDK_VERSION" ]]; then
  echo "Expected .NET SDK $NETWASM_QUALIFY_SDK_VERSION; selected $actual_sdk" >&2
  exit 1
fi
printf 'Qualifying minimum .NET SDK %s\n' "$actual_sdk"

# Exercise the exact first-use path before any qualification-only restore or
# build step can prepare the project. This is the command sequence shown to a
# new user after installing the template, with an empty isolated package cache.
if [[ "$test_collectors" == false ]]; then
assert_run_42 "$work_root/app-first-run.log" \
  --project "$app_project" --disable-build-servers

run_log "$work_root/app-restore-debug.log" \
  dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
    --disable-build-servers --nologo
evaluated_netwasm_sdk_version="$(dotnet msbuild "$app_project" \
  -getProperty:NetWasmSdkPackageVersion -nologo | tr -d '\r')"
evaluated_netwasm_sdk_root="$(dotnet msbuild "$app_project" \
  -getProperty:NetWasmSdkPackageRoot -nologo | tr -d '\r')"
if [[ "$evaluated_netwasm_sdk_version" != "$version" || -z "$evaluated_netwasm_sdk_root" ]]; then
  echo "The evaluated NetWasm SDK package does not match the candidate." >&2
  exit 1
fi
if [[ -n "$sdk_evaluation_output" ]]; then
  python3 - "$sdk_evaluation_output" "$evaluated_netwasm_sdk_version" \
    "$evaluated_netwasm_sdk_root" <<'PY'
import json
import sys
from pathlib import Path

output = Path(sys.argv[1])
if output.exists():
    raise SystemExit(f"SDK evaluation evidence already exists: {output}")
output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(json.dumps({
    "packageVersion": sys.argv[2],
    "packageRoot": str(Path(sys.argv[3]).resolve()),
}, indent=2) + "\n", encoding="utf-8")
PY
fi
if [[ -n "$asset_receipt_output" ]]; then
  python3 "$source_root/eng/verify-managed-candidate-assets.py" \
    --assets "$app_root/obj/project.assets.json" \
    --sdk-evaluation "$sdk_evaluation_output" \
    --packages-root "$package_cache_root" \
    --producer-manifest "$producer_manifest" \
    --candidate-version "$version" \
    --released-baseline-version "$host_tools_version" \
    --output "$asset_receipt_output"
fi
if [[ "$collector_canary" == true ]]; then
  run_log "$work_root/collector-unset-property.log" \
    dotnet msbuild "$app_project" -getProperty:NetWasmGarbageCollector -nologo -v:quiet
  python3 - "$work_root/collector-unset-property.log" \
    "$package_cache_root/netwasm.runtime.pack/$version/runtime/runtime-pack.json" <<'PY'
import json
import sys
from pathlib import Path

assert not Path(sys.argv[1]).read_text().strip(), 'Default canary must leave the collector property unset'
manifest = json.loads(Path(sys.argv[2]).read_text())
assert manifest['defaultGarbageCollector'] == 'Compact'
assert len(manifest['targets']) == 6
assert {(target['target'], target['garbageCollector']) for target in manifest['targets']} == {
    (target, collector) for target in ('wasm32', 'wasm64') for collector in ('Compact', 'NetWasm', 'Bump')
}
PY
  # Keep the first-use default proof above. Switch the same ordinary project
  # without cleaning or changing its package graph, then inspect resolved output.
  sequence=0
  for selection in Default Compact NetWasm Bump Compact; do
    sequence=$((sequence + 1))
    collector_arguments=()
    expected_collector=Compact
    if [[ "$selection" != Default ]]; then
      collector_arguments=(-p:NetWasmGarbageCollector="$selection")
      expected_collector="$selection"
    fi
    assert_run_42 "$work_root/collector-$sequence-run.log" \
      --project "$app_project" -c Release --no-restore \
      --disable-build-servers "${collector_arguments[@]}"
    # Snapshot the runnable component before the metadata build can replace it.
    node --input-type=module - \
      "$app_root/bin/Release/$app_target_framework/NetWasmApp.wasm" \
      "$work_root/collector-$sequence-final.json" <<'JS'
import { readFileSync, writeFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { brotliCompressSync, constants } from 'node:zlib';
const [artifactPath, receiptPath] = process.argv.slice(2);
const bytes = readFileSync(artifactPath);
writeFileSync(receiptPath, JSON.stringify({
  sha256: createHash('sha256').update(bytes).digest('hex'),
  rawBytes: bytes.length,
  brotli11Bytes: brotliCompressSync(bytes, {
    params: { [constants.BROTLI_PARAM_QUALITY]: 11 },
  }).length,
  compressionNodeVersion: process.version,
}, null, 2) + '\n');
JS
    run_log "$work_root/collector-$sequence-metadata.log" \
      dotnet msbuild "$app_project" -t:Build -p:Configuration=Release \
        "${collector_arguments[@]}" \
        -getItem:NetWasmComponentRuntime -nologo -v:quiet
    python3 - "$work_root/collector-$sequence-metadata.log" "$expected_collector" \
      "$work_root/collector-$sequence.json" \
      "$work_root/collector-$sequence-final.json" \
      "$app_root/bin/Release/$app_target_framework/NetWasmApp.wasm" <<'PY'
import hashlib
import json
import sys
from pathlib import Path

text = Path(sys.argv[1]).read_text(encoding="utf-8")
# MSBuild may write build messages before its final evaluation JSON.
start = text.rfind("\n{")
evaluation = json.loads(text[start + 1:] if start >= 0 else text)
modules = evaluation["Items"]["NetWasmComponentRuntime"]
if len(modules) != 1 or modules[0]["GarbageCollector"] != sys.argv[2]:
    raise ValueError("The resolved runtime collector does not match the selection.")
module = modules[0]
runtime = Path(module["Identity"])
digest = hashlib.sha256(runtime.read_bytes()).hexdigest()
if digest != module["Digest"]:
    raise ValueError("The runtime bytes do not match their materialization metadata.")
final = json.loads(Path(sys.argv[4]).read_text())
if hashlib.sha256(Path(sys.argv[5]).read_bytes()).hexdigest() != final["sha256"]:
    raise ValueError("The metadata build changed the previously executed final artifact.")
Path(sys.argv[3]).write_text(json.dumps({
    "collector": module["GarbageCollector"],
    "target": module["WasmTarget"],
    "runtimeSha256": digest,
    "runtimeBytes": runtime.stat().st_size,
}, indent=2) + "\n", encoding="utf-8")
PY
  done
  python3 - "$work_root" <<'PY'
import json
import sys
from pathlib import Path

# Default, Compact, NetWasm, Bump and Compact again: the default is Compact, the
# three collectors differ, and switching back reproduces Compact's bytes.
root = Path(sys.argv[1])
rows = [json.loads((root / f"collector-{i}.json").read_text()) for i in range(1, 6)]
if (rows[0] != rows[1] or rows[1] != rows[4] or
        len({row["runtimeSha256"] for row in rows[1:4]}) != 3):
    raise ValueError("Switching collectors did not reproduce the correct runtime bytes.")
finals = [json.loads((root / f"collector-{i}-final.json").read_text()) for i in range(1, 6)]
if (finals[0] != finals[1] or finals[1] != finals[4] or
        len({row["sha256"] for row in finals[1:4]}) != 3):
    raise ValueError("Switching collectors did not reproduce the correct runnable artifacts.")
PY
  cp "$app_root/Program.cs" "$work_root/collector-original.Program.cs"
  cp "$source_root/eng/collector-canary/BumpRootFrameCanary.cs" \
    "$app_root/Program.cs"
  assert_run_42 "$work_root/collector-bump-root-frame-run.log" \
    --project "$app_project" -c Release --no-restore \
    --disable-build-servers -p:NetWasmGarbageCollector=Bump
  assert_run_42 "$work_root/collector-bump-root-frame-wasm64-run.log" \
    --project "$app_project" -c Release --no-restore \
    --disable-build-servers -p:NetWasmGarbageCollector=Bump \
    -p:NetWasmTarget=wasm64 -p:NetWasmRawWasm=true
  cp "$work_root/collector-original.Program.cs" "$app_root/Program.cs"
  # Main receives application arguments, while Environment retains one logical
  # program-name entry. Exercise the ordinary launcher, not an engine wrapper.
  cp "$app_project" "$work_root/arguments-original.csproj"
  cp "$source_root/eng/collector-canary/ManagedArgumentsCanary.cs" "$app_root/Program.cs"
  python3 - "$app_project" <<'PY'
import sys
import xml.etree.ElementTree as ET
path = sys.argv[1]
tree = ET.parse(path)
root = tree.getroot()
namespace = root.tag.split('}')[0] + '}' if root.tag.startswith('{') else ''
group = ET.SubElement(root, namespace + 'ItemGroup')
ET.SubElement(group, namespace + 'NetWasmArgument', Include='configured value')
tree.write(path, encoding='utf-8', xml_declaration=False)
PY
  for target in wasm32 wasm64; do
    raw_wasm=false
    if [[ "$target" = wasm64 ]]; then raw_wasm=true; fi
    run_log "$work_root/arguments-$target-restore.log" \
      dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
        --disable-build-servers --nologo -p:NetWasmTarget="$target" -p:NetWasmRawWasm="$raw_wasm"
    assert_run_42 "$work_root/arguments-$target-run.log" \
      --project "$app_project" -c Release --no-restore --disable-build-servers \
      -p:NetWasmTarget="$target" -p:NetWasmRawWasm="$raw_wasm" \
      -- first "" "two words" "λ"
    assert_run_42 "$work_root/arguments-$target-no-build.log" \
      --project "$app_project" -c Release --no-build --no-restore --disable-build-servers \
      -p:NetWasmTarget="$target" -p:NetWasmRawWasm="$raw_wasm" \
      -- first "" "two words" "λ"
  done
  cp "$work_root/arguments-original.csproj" "$app_project"
  cp "$work_root/collector-original.Program.cs" "$app_root/Program.cs"
  library_root="$consumer_root/library"
  library_project="$library_root/RuntimeLibrary.csproj"
  run_log "$work_root/collector-library-create.log" \
    dotnet new netwasm-lib -n RuntimeLibrary -o "$library_root"
  run_log "$work_root/collector-library-build.log" \
    dotnet build "$library_project" -c Release --disable-build-servers \
      --nologo -p:NetWasmGarbageCollector=invalid
  python3 - "$library_root/obj/project.assets.json" <<'PY'
import json
import sys
from pathlib import Path

assets = json.loads(Path(sys.argv[1]).read_text())
if any(identity.lower().startswith("netwasm.hosttools.") for identity in assets["libraries"]):
    raise ValueError("A collector-neutral library restored development host tools.")
PY
  run_log "$work_root/collector-library-reference.log" \
    dotnet add "$app_project" reference "$library_project"
  assert_run_42 "$work_root/collector-library-run.log" \
    --project "$app_project" -c Release --disable-build-servers \
    -p:NetWasmGarbageCollector=Compact
  expect_failure_contains "$work_root/collector-invalid.log" NWPACK007 \
    dotnet build "$app_project" --no-restore --disable-build-servers \
      -p:NetWasmGarbageCollector=compact -nologo
  expect_failure_contains "$work_root/collector-custom-runtime-rejected.log" NWPACK006 \
    dotnet build "$app_project" --no-restore --disable-build-servers \
      -p:NetWasmRuntimeModulePath="$consumer_root/custom.wasm" -nologo
  printf 'Collector consumer canary PASS\n'
  exit 0
fi
evaluated_sdk="$(dotnet msbuild "$app_project" -getProperty:NETCoreSdkVersion -nologo | tr -d '\r')"
if [[ "$evaluated_sdk" != "$NETWASM_QUALIFY_SDK_VERSION" ]]; then
  echo "Expected MSBuild SDK $NETWASM_QUALIFY_SDK_VERSION; evaluated $evaluated_sdk" >&2
  exit 1
fi
printf 'MSBuild evaluated .NET SDK %s\n' "$evaluated_sdk"
run_log "$work_root/app-build-debug.log" \
  dotnet build "$app_project" -c Debug --no-restore \
    --disable-build-servers --nologo -v:normal
assert_log_contains "$work_root/app-build-debug.log" 'NetWasm host tools: Node=Package '
assert_log_contains "$work_root/app-build-debug.log" 'wasm-ld=Package '
assert_log_contains "$work_root/app-build-debug.log" 'Binaryen=native'
assert_run_42 "$work_root/app-run-debug.log" \
  --project "$app_project" -c Debug --no-build --no-restore \
  --disable-build-servers
host_rid="$(dotnet msbuild "$app_project" \
  -getProperty:_NetWasmHostRid -nologo | tr -d '\r')"
[[ -n "$host_rid" ]] || {
  echo "The SDK did not evaluate a development-host RID" >&2
  exit 1
}
host_package_root="$package_cache_root/netwasm.hosttools.$host_rid/$host_tools_version"
node_name=node
if [[ "$host_rid" == win-* ]]; then
  node_name=node.exe
fi
node_override="$consumer_root/override/$node_name"
mkdir -p "$(dirname "$node_override")"
cp -p "$host_package_root/tools/bin/$node_name" "$node_override"
dotnet_node_override="$node_override"
if command -v cygpath >/dev/null 2>&1; then
  dotnet_node_override="$(cygpath -w "$node_override")"
fi
export NETWASM_NODE_PATH="$dotnet_node_override"
run_log "$work_root/valid-node-override.log" \
  dotnet msbuild "$app_project" -target:NetWasmSdkResolveBuildEnvironment \
    -v:normal -nologo
assert_log_contains "$work_root/valid-node-override.log" 'Node=Override '
unset NETWASM_NODE_PATH
shadow_path="$consumer_root/conflicting-path"
mkdir -p "$shadow_path"
for tool in node wasm-ld wasm-opt wasm-merge; do
  tool_name="$tool"
  if [[ "$host_rid" == win-* ]]; then
    tool_name="$tool.exe"
  fi
  printf '%s\n' 'intentionally invalid PATH tool' > "$shadow_path/$tool_name"
  chmod +x "$shadow_path/$tool_name"
done
run_log "$work_root/conflicting-path.log" \
  env PATH="$shadow_path:$PATH" dotnet msbuild "$app_project" \
    -target:NetWasmSdkResolveBuildEnvironment -v:normal -nologo
assert_log_contains "$work_root/conflicting-path.log" 'Node=Package '
assert_log_contains "$work_root/conflicting-path.log" 'wasm-ld=Package '
assert_log_contains "$work_root/conflicting-path.log" 'Binaryen=native'
expect_failure_contains "$work_root/missing-host-package.log" 'NWSDK042' \
  dotnet msbuild "$app_project" -target:NetWasmSdkResolveBuildEnvironment \
    -p:NetWasmHostToolsPackageRoot="$consumer_root/absent-host-package" -nologo
export NETWASM_NODE_PATH="$consumer_root/absent-node"
expect_failure_contains "$work_root/invalid-node-override.log" 'NWSDK040' \
  dotnet msbuild "$app_project" -target:NetWasmSdkResolveBuildEnvironment \
    -nologo
unset NETWASM_NODE_PATH
expect_failure_contains "$work_root/unsupported-host.log" 'NWSDK041' \
  dotnet msbuild "$app_project" -target:NetWasmSdkValidateHostToolsHost \
    -p:NETCoreSdkRuntimeIdentifier=freebsd-x64 \
    -p:NETCoreSdkPortableRuntimeIdentifier=freebsd-x64 -nologo
# Distribution-built SDKs report their distribution's RID; the host tools
# follow the portable RID the SDK reports beside it.
host_architecture="${host_rid##*-}"
for distribution in arch fedora.42 rhel.9 ubuntu.24.04; do
  distribution_rid="$distribution-$host_architecture"
  run_log "$work_root/distribution-host-$distribution_rid.log" \
    dotnet msbuild "$app_project" \
      -target:NetWasmSdkValidateHostToolsHost\;NetWasmSdkResolveBuildEnvironment \
      -p:NETCoreSdkRuntimeIdentifier="$distribution_rid" -v:normal -nologo
  assert_log_contains "$work_root/distribution-host-$distribution_rid.log" 'Node=Package '
done
# Distributions package only the 10.0.1xx SDK, which cannot restore the
# framework; such a build stops before restore and names Microsoft's SDK.
expect_failure_contains "$work_root/distribution-sdk-band.log" 'NWSDK086' \
  dotnet msbuild "$app_project" -target:NetWasmSdkValidateSdkVersion \
    -p:NETCoreSdkVersion=10.0.113 \
    -p:NETCoreSdkRuntimeIdentifier="arch-$host_architecture" -nologo
assert_log_contains "$work_root/distribution-sdk-band.log" 'Linux distribution packages ship the 10.0.1xx SDK'
expect_failure_contains "$work_root/emulated-host.log" 'NWSDK044' \
  dotnet msbuild "$app_project" -target:NetWasmSdkValidateHostToolsHost \
    -p:NETCoreSdkRuntimeIdentifier=win-x64 \
    -p:NETCoreSdkPortableRuntimeIdentifier=win-x64 \
    -p:NetWasmBuildHostOSArchitecture=Arm64 -nologo
run_log "$work_root/app-clean-debug.log" \
  dotnet clean "$app_project" -c Debug --disable-build-servers --nologo
assert_run_42 "$work_root/app-after-clean.log" \
  --project "$app_project" -c Debug --no-restore --disable-build-servers

for target in wasm32 wasm64; do
  target_arguments=(-p:NetWasmTarget="$target")
  if [[ "$target" = wasm64 ]]; then
    target_arguments+=(-p:NetWasmRawWasm=true)
  fi
  rm -rf "$app_root/obj" "$app_root/bin"
  run_log "$work_root/app-restore-$target.log" \
    dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
      --disable-build-servers --nologo "${target_arguments[@]}"
  run_log "$work_root/app-build-$target.log" \
    dotnet build "$app_project" -c Release --no-restore \
      --disable-build-servers --nologo "${target_arguments[@]}"
  assert_run_42 "$work_root/app-run-$target.log" \
    --project "$app_project" -c Release --no-build --no-restore \
    --disable-build-servers "${target_arguments[@]}"
  if [[ "$target" = wasm32 ]]; then
    run_log "$work_root/app-publish-local.log" \
      dotnet publish "$app_project" -c Release --no-restore \
        --disable-build-servers --nologo \
        -p:NetWasmPublishTarget=portable -o "$consumer_root/publish/local"
    run_log "$work_root/app-publish-browser.log" \
      dotnet publish "$app_project" -c Release --no-restore \
        --disable-build-servers --nologo \
        -p:NetWasmPublishTarget=browser -o "$consumer_root/publish"
    [[ -f "$consumer_root/publish/local/deployment.json" ]] || {
      echo "Portable publish is missing deployment.json" >&2
      exit 1
    }
    [[ -f "$consumer_root/publish/browser/deployment.json" ]] || {
      echo "Browser publish is missing deployment.json" >&2
      exit 1
    }
    [[ -f "$consumer_root/publish/browser/netwasm.browser.mjs" ]] || {
      echo "Browser publish is missing its entry module" >&2
      exit 1
    }
    # A browser publish of the built application, as dotnet run stages it
    # (issue #140), prepares the deployment the build did not.
    run_log "$work_root/app-publish-browser-no-build.log" \
      dotnet publish "$app_project" -c Release --no-build --no-restore \
        --disable-build-servers --nologo \
        -p:NetWasmPublishTarget=browser -o "$consumer_root/publish-no-build"
    [[ -f "$consumer_root/publish-no-build/browser/netwasm.browser.mjs" ]] || {
      echo "A no-build browser publish is missing its entry module" >&2
      exit 1
    }
    if [[ "${NETWASM_QUALIFY_SDK_VERSION:-}" == 10.* ||
          "${NETWASM_QUALIFY_SDK_VERSION:-}" == 11.* ]]; then
      published_component="$consumer_root/publish/local/NetWasmApp.wasm"
      expected_component_bytes="$(tr -d '[:space:]' < \
        "$source_root/eng/size-canary/expected-package-component-bytes.txt")"
      actual_component_bytes="$(wc -c < "$published_component" | tr -d ' ')"
      if [[ "$actual_component_bytes" != "$expected_component_bytes" ]]; then
        printf 'Console42 package component size mismatch: expected %s bytes, found %s bytes\n' \
          "$expected_component_bytes" "$actual_component_bytes" >&2
        exit 1
      fi
    fi
    # Here and below the list is read to its end: under pipefail, a grep that stops at its first match can fail find,
    # and the check would pass.
    if [[ -n "$(find "$consumer_root/publish" -type f \( \
        -name node -o -name node.exe -o \
        -name wasm-ld -o -name wasm-ld.exe -o \
        -name wasm-opt -o -name wasm-opt.exe -o \
        -name wasm-merge -o -name wasm-merge.exe \))" ]]; then
      echo "Publish output contains a development-host executable" >&2
      exit 1
    fi
    run_log "$work_root/app-lock-restore.log" \
      dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
        -p:RestorePackagesWithLockFile=true --disable-build-servers --nologo
    [[ -f "$app_root/packages.$host_rid.lock.json" ]] || {
      echo "Restore did not create the host-qualified lock file" >&2
      exit 1
    }
    run_log "$work_root/app-locked-restore.log" \
      dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
        -p:RestorePackagesWithLockFile=true --locked-mode \
        --disable-build-servers --nologo
  fi
done

if [[ "${NETWASM_QUALIFY_SDK_VERSION:-}" == 11.* ]]; then
  cat > "$app_root/Program.cs" <<'EOF'
using System;

public sealed record Cat(int Value);
public sealed record Dog(int Value);
public union Pet(Cat, Dog);
public sealed class Holder<T>(T value)
{
    public T Value = value;
}

public static class Program
{
    public static int Main()
    {
        Pet[] values = [new Cat(20), new Dog(22)];
        var holder = new Holder<Pet>(values[1]);
        object boxed = holder.Value;
        var before = GC.CollectionCount(0);
        for (var index = 0; index < 4096; index++)
        {
            _ = new byte[1024];
        }
        GC.Collect();
        var after = GC.CollectionCount(0);
        var sum = values[0] switch { Cat cat => cat.Value, Dog dog => dog.Value }
            + ((Pet)boxed switch { Cat cat => cat.Value, Dog dog => dog.Value });
        if (after <= before || sum != 42 || holder.Value is not Dog { Value: 22 })
        {
            return 1;
        }
        Console.WriteLine(42);
        return 0;
    }
}
EOF
  for configuration in Debug Release; do
    for target in wasm32 wasm64; do
      target_arguments=(-p:NetWasmTarget="$target")
      if [[ "$target" = wasm64 ]]; then
        target_arguments+=(-p:NetWasmRawWasm=true)
      fi
      rm -rf "$app_root/obj" "$app_root/bin"
      run_log "$work_root/csharp15-gc-restore-$configuration-$target.log" \
        dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
          --disable-build-servers --nologo "${target_arguments[@]}"
      run_log "$work_root/csharp15-gc-build-$configuration-$target.log" \
        dotnet build "$app_project" -c "$configuration" --no-restore \
          --disable-build-servers --nologo -p:LangVersion=15.0 \
          -p:NetWasmOptimization=None "${target_arguments[@]}"
      assert_run_42 "$work_root/csharp15-gc-run-$configuration-$target.log" \
        --project "$app_project" -c "$configuration" --no-build --no-restore \
        --disable-build-servers -p:LangVersion=15.0 \
        -p:NetWasmOptimization=None "${target_arguments[@]}"
    done
  done
fi

# A command program's asynchronous Main runs its own event loop, on the Component
# Model's waitable sets, to completion on both targets.
cat > "$app_root/Program.cs" <<'EOF'
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

// A command program runs an asynchronous Main on its own event loop.
internal static class Program
{
    public static async Task<int> Main()
    {
        if (CompletedAsync().Result != 7)
        {
            return 1;
        }

        var order = new List<int>();
        await Task.Yield();
        order.Add(1);
        await Task.Delay(5);
        order.Add(2);
        var results = await Task.WhenAll(Step(order, 3, 10), Step(order, 0, 20), Step(order, 1, 30));
        if (results[0] + results[1] + results[2] != 60)
        {
            return 2;
        }

        await Task.Delay(1).ConfigureAwait(false);
        using (var timeout = new CancellationTokenSource())
        {
            timeout.CancelAfter(1);
            try
            {
                await Task.Delay(Timeout.Infinite, timeout.Token);
                return 3;
            }
            catch (TaskCanceledException)
            {
                order.Add(9);
            }
        }

        try
        {
            await FailAsync();
            return 4;
        }
        catch (InvalidOperationException exception) when (exception.Message == "expected")
        {
        }

        if (order.Count != 6 || order[0] != 1 || order[1] != 2 || order[5] != 9)
        {
            return 5;
        }

        Console.WriteLine(42);
        return 0;
    }

    private static async Task<int> CompletedAsync()
    {
        await Task.CompletedTask;
        return await new ValueTask<int>(7);
    }

    private static async Task<int> Step(List<int> order, int delay, int value)
    {
        await Task.Delay(delay);
        order.Add(value);
        return value;
    }

    private static async Task FailAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("expected");
    }
}
EOF
for target in wasm32 wasm64; do
  target_arguments=(-p:NetWasmTarget="$target")
  if [[ "$target" = wasm64 ]]; then
    target_arguments+=(-p:NetWasmRawWasm=true)
  fi
  rm -rf "$app_root/obj" "$app_root/bin"
  run_log "$work_root/async-command-restore-$target.log" \
    dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
      --disable-build-servers --nologo "${target_arguments[@]}"
  assert_run_42 "$work_root/async-command-run-$target.log" \
    --project "$app_project" -c Release --no-restore --disable-build-servers \
    "${target_arguments[@]}"
done

# A program writes, reads and deletes a file in its working directory and in its temporary
# directory under dotnet run: the host lets it open files inside the directories it preopens
# on every host, Windows (backslash real paths) included.
cat > "$app_root/Program.cs" <<'EOF'
using System;
using System.IO;

internal static class Program
{
    public static int Main()
    {
        var status = 0;
        foreach (var path in new[] { "file-access-probe.txt", Path.Combine(Path.GetTempPath(), "file-access-probe.txt") })
        {
            try
            {
                File.WriteAllText(path, "hello " + path);
                File.AppendAllText(path, "!");
                var read = File.ReadAllText(path);
                File.Delete(path);
                if (read != "hello " + path + "!" || File.Exists(path))
                {
                    Console.WriteLine($"FAIL {path}: read '{read}', exists after delete {File.Exists(path)}");
                    status = 1;
                }
            }
            catch (Exception exception)
            {
                Console.WriteLine($"FAIL {path}: {exception.GetType().Name}: {exception.Message}");
                status = 1;
            }
        }
        if (status == 0)
        {
            Console.WriteLine(42);
        }
        return status;
    }
}
EOF
for target in wasm32 wasm64; do
  target_arguments=(-p:NetWasmTarget="$target")
  if [[ "$target" = wasm64 ]]; then
    target_arguments+=(-p:NetWasmRawWasm=true)
  fi
  rm -rf "${app_root:?}/obj" "${app_root:?}/bin"
  run_log "$work_root/file-access-restore-$target.log" \
    dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
      --disable-build-servers --nologo "${target_arguments[@]}"
  assert_run_42 "$work_root/file-access-run-$target.log" \
    --project "$app_project" -c Release --no-restore --disable-build-servers \
    "${target_arguments[@]}"
done

# An HTTP client sends 3,000 requests, half with a body, in a 64 MB JavaScript heap: the
# host releases each request's response, body streams, trailers and cancelled timeout once
# the program is done with them, instead of keeping them for the rest of the run.
cat > "$app_root/Program.cs" <<'EOF'
using System;
using System.Net.Http;
using System.Threading.Tasks;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using var client = new HttpClient();
        var body = new byte[1024];
        var received = 0L;
        for (var request = 0; request < 3000; request++)
        {
            if (request % 2 == 0)
            {
                received += (await client.GetByteArrayAsync(args[0])).Length;
            }
            else
            {
                using var response = await client.PostAsync(args[0], new ByteArrayContent(body));
                received += (await response.Content.ReadAsByteArrayAsync()).Length;
            }
        }
        if (received != 3000L * 1024)
        {
            return 1;
        }
        Console.WriteLine(42);
        return 0;
    }
}
EOF
http_port_file="$work_root/http-server.port"
node --input-type=module -e '
import { createServer } from "node:http";
import { writeFileSync } from "node:fs";
const body = Buffer.alloc(1024, 120);
const server = createServer((request, response) => { request.resume(); request.on("end", () => response.end(body)); });
server.listen(0, "127.0.0.1", () => writeFileSync(process.argv[1], String(server.address().port)));
setTimeout(() => process.exit(0), 1_800_000);
' "$http_port_file" > "$work_root/http-server.log" 2>&1 &
http_server=$!
# A busy Windows runner can take longer than ten seconds to start node, so wait up to a minute, but stop at once if
# node exits.
for _ in $(seq 1 600); do
  [[ -s "$http_port_file" ]] && break
  kill -0 "$http_server" 2>/dev/null || break
  sleep 0.1
done
[[ -s "$http_port_file" ]] || {
  echo "Qualification stage failed: the local HTTP server did not start" >&2
  cat "$work_root/http-server.log" >&2
  exit 1
}
http_url="http://127.0.0.1:$(cat "$http_port_file")/"
for target in wasm32 wasm64; do
  target_arguments=(-p:NetWasmTarget="$target")
  if [[ "$target" = wasm64 ]]; then
    target_arguments+=(-p:NetWasmRawWasm=true)
  fi
  rm -rf "$app_root/obj" "$app_root/bin"
  run_log "$work_root/http-client-restore-$target.log" \
    dotnet restore "$app_project" --configfile "$work_root/NuGet.Config" \
      --disable-build-servers --nologo "${target_arguments[@]}"
  NODE_OPTIONS=--max-old-space-size=64 assert_run_42 "$work_root/http-client-run-$target.log" \
    --project "$app_project" -c Release --no-restore --disable-build-servers \
    "${target_arguments[@]}" -- "$http_url"
done
kill "$http_server"

library_root="$consumer_root/library"
library_project="$library_root/RuntimeLibrary.csproj"
library_packages="$consumer_root/library-packages"
mkdir -p "$library_packages"
run_log "$work_root/library-create.log" \
  dotnet new netwasm-lib -n RuntimeLibrary -o "$library_root"
run_log "$work_root/library-restore.log" \
  dotnet restore "$library_project" --configfile "$work_root/NuGet.Config" \
    --disable-build-servers --nologo
if grep -Fqi 'NetWasm.HostTools.' "$library_root/obj/project.assets.json"; then
  echo "A plain library restored a development-host tools package" >&2
  exit 1
fi
run_log "$work_root/library-build.log" \
  dotnet build "$library_project" -c Release --no-restore \
    --disable-build-servers --nologo
run_log "$work_root/library-pack.log" \
  dotnet pack "$library_project" -c Release --no-restore \
    --disable-build-servers --nologo -o "$library_packages"
[[ -f "$library_packages/RuntimeLibrary.1.0.0.nupkg" ]] || {
  echo "Dual-target library package is missing" >&2
  exit 1
}

dotnet_library_packages="$library_packages"
if command -v cygpath >/dev/null 2>&1; then
  dotnet_library_packages="$(cygpath -w "$library_packages")"
fi
cat > "$work_root/NuGet.WithLibrary.Config" <<EOF
<configuration>
  <packageSources>
    <clear />
    <add key="candidate" value="$dotnet_package_root" />
    <add key="library" value="$dotnet_library_packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
  </packageSources>
</configuration>
EOF

wasm_consumer_root="$consumer_root/transitive-wasm"
desktop_consumer_root="$consumer_root/transitive-desktop"
mkdir -p "$wasm_consumer_root" "$desktop_consumer_root"
cp "$app_root/global.json" "$wasm_consumer_root/global.json"
cat > "$wasm_consumer_root/TransitiveWasm.csproj" <<EOF
<Project Sdk="NetWasm.Sdk/${version}">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>${app_target_framework}</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="RuntimeLibrary" Version="1.0.0" />
  </ItemGroup>
</Project>
EOF
desktop_target_framework=net10.0
if [[ "${NETWASM_QUALIFY_SDK_VERSION:-}" == 11.* ]]; then
  desktop_target_framework=net11.0
fi
cat > "$desktop_consumer_root/TransitiveDesktop.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>${desktop_target_framework}</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="RuntimeLibrary" Version="1.0.0" />
  </ItemGroup>
</Project>
EOF
for root in "$wasm_consumer_root" "$desktop_consumer_root"; do
  cat > "$root/Program.cs" <<'EOF'
using System;
Console.WriteLine(RuntimeLibrary.Class1.GetMessage());
EOF
done
run_log "$work_root/transitive-wasm-restore.log" \
  dotnet restore "$wasm_consumer_root/TransitiveWasm.csproj" \
    --configfile "$work_root/NuGet.WithLibrary.Config" \
    --disable-build-servers --nologo
run_log "$work_root/transitive-desktop-restore.log" \
  dotnet restore "$desktop_consumer_root/TransitiveDesktop.csproj" \
    --configfile "$work_root/NuGet.WithLibrary.Config" \
    --disable-build-servers --nologo
if grep -Fqi 'NetWasm.HostTools.' \
    "$desktop_consumer_root/obj/project.assets.json"; then
  echo "A desktop consumer restored a development-host tools package" >&2
  exit 1
fi
assert_run_42 "$work_root/transitive-wasm-run.log" \
  --project "$wasm_consumer_root/TransitiveWasm.csproj" -c Debug \
  --no-restore --disable-build-servers
assert_run_42 "$work_root/transitive-desktop-run.log" \
  --project "$desktop_consumer_root/TransitiveDesktop.csproj" -c Debug \
  --no-restore --disable-build-servers
fi

cat > "$work_root/NuGet.Candidate.Config" <<EOF
<configuration>
  <packageSources>
    <clear />
    <add key="candidate" value="$dotnet_package_root" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
EOF

if [[ "$skip_test_consumers" == false && "$skip_tunit_consumer" == false ]]; then
selections=("")
if [[ "$test_collectors" == true ]]; then
  selections=(Compact NetWasm)
  cp "$source_root/eng/qualify-sdk-consumers.sh" "$work_root/qualified-runner.sh"
fi
for selection in "${selections[@]}"; do
test_root="$consumer_root/tunit"
test_log_root="$work_root"
test_selection=()
if [[ -n "$selection" ]]; then
  test_root="$consumer_root/tunit-$selection"
  test_log_root="$work_root/test-$selection"
  test_selection=(-p:NetWasmGarbageCollector="$selection")
fi
mkdir -p "$test_log_root"
mkdir -p "$test_root"
cp "$app_root/global.json" "$test_root/global.json"
# The released TUnit that NetWasm.App's suites pin. The consumer leaves NetWasmTypeNames unset, as a user's test project
# does, so the package's own props decide it: NetWasm.TUnit 0.14.2 to 0.17.0 set true, which builds with warning NWSDK118.
tunit_version="$(python3 - "$source_root/tests/libraries/Directory.Build.props" <<'PY'
import sys
import xml.etree.ElementTree as ET
version = ET.parse(sys.argv[1]).getroot().findtext('PropertyGroup/NetWasmTUnitPackageVersion')
if not version:
    raise SystemExit('NetWasmTUnitPackageVersion is not set in tests/libraries/Directory.Build.props.')
print(version)
PY
)"
printf '<Project Sdk="NetWasm.Sdk/%s">\n' "$version" > "$test_root/RuntimeHostTests.csproj"
# This consumer uses the released TUnit-NetWasm pinned in tests/libraries, which ships for net10.0-netwasm1.0: a netwasm0.1 project cannot restore it.
cat >> "$test_root/RuntimeHostTests.csproj" <<EOF
  <PropertyGroup>
    <TargetFramework>net10.0-netwasm</TargetFramework>
    <IsTestProject>true</IsTestProject>
    <Nullable>enable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="NetWasm.TUnit" Version="${tunit_version}" />
  </ItemGroup>
</Project>
EOF
cat > "$test_root/Tests.cs" <<'EOF'
using System.Threading.Tasks;
using System;
using TUnit.Assertions;
using TUnit.Core;

public sealed class Tests
{
    [Test]
    public async Task AnswerIsFortyTwo()
    {
        var survivor = new byte[4096];
        survivor[0] = 42;
        survivor[^1] = 43;
        var collections = GC.CollectionCount(0);
        GC.Collect();
        await Assert.That(GC.CollectionCount(0) > collections).IsEqualTo(true);
        await Assert.That(survivor[0]).IsEqualTo((byte)42);
        await Assert.That(survivor[^1]).IsEqualTo((byte)43);
        await Assert.That(42).IsEqualTo(42);
    }
}
EOF
run_log "$test_log_root/tunit-restore.log" \
  dotnet restore "$test_root/RuntimeHostTests.csproj" \
    --configfile "$work_root/NuGet.Candidate.Config" \
    --disable-build-servers --nologo "${test_selection[@]}"
if [[ "$test_collectors" == true ]]; then
  run_log "$test_log_root/sdk-evaluation.log" dotnet msbuild "$test_root/RuntimeHostTests.csproj" \
    -getProperty:NetWasmSdkPackageVersion,NetWasmSdkPackageRoot -nologo
  python3 - "$test_log_root" <<'PY'
import json
import sys
from pathlib import Path
root = Path(sys.argv[1])
props = json.loads((root / 'sdk-evaluation.log').read_text())['Properties']
(root / 'sdk-evaluation.json').write_text(json.dumps({
    'packageVersion': props['NetWasmSdkPackageVersion'],
    'packageRoot': props['NetWasmSdkPackageRoot'],
}))
PY
  run_log "$test_log_root/assets-before.log" python3 "$source_root/eng/verify-managed-candidate-assets.py" \
    --assets "$test_root/obj/project.assets.json" --sdk-evaluation "$test_log_root/sdk-evaluation.json" \
    --packages-root "$package_cache_root" --producer-manifest "$producer_manifest" \
    --candidate-version "$version" --released-baseline-version "$host_tools_version" \
    --output "$test_log_root/assets-before.json"
fi
run_log "$test_log_root/tunit-test.log" \
  dotnet test "$test_root/RuntimeHostTests.csproj" -c Debug --no-restore \
    --disable-build-servers --nologo "${test_selection[@]}"
assert_log_contains "$test_log_root/tunit-test.log" 'Passed!'
if [[ "$test_collectors" == true ]]; then
  check_test_counts "$test_log_root/tunit-test.log" passing
  cp "$test_root/Tests.cs" "$test_log_root/passing.Tests.cs"
  check_test_payload snapshot passing
  run_log "$test_log_root/runtime-metadata.log" dotnet msbuild "$test_root/RuntimeHostTests.csproj" \
    -t:Build -p:Configuration=Debug "${test_selection[@]}" \
    -getItem:NetWasmComponentRuntime -nologo -v:quiet
  python3 - "$test_log_root" "$selection" <<'PY'
import hashlib
import json
import sys
from pathlib import Path
root = Path(sys.argv[1])
text = (root / 'runtime-metadata.log').read_text()
start = text.rfind('\n{')
items = json.loads(text[start + 1:] if start >= 0 else text)['Items']['NetWasmComponentRuntime']
assert len(items) == 1
runtime = items[0]
assert runtime['GarbageCollector'] == sys.argv[2]
assert runtime['WasmTarget'] == 'wasm32'
assert hashlib.sha256(Path(runtime['Identity']).read_bytes()).hexdigest() == runtime['Digest']
(root / 'runtime.json').write_text(json.dumps({
    'collector': runtime['GarbageCollector'], 'target': runtime['WasmTarget'], 'sha256': runtime['Digest'],
}))
PY
  check_test_payload verify passing
fi
run_log "$test_log_root/tunit-no-build.log" \
  dotnet test "$test_root/RuntimeHostTests.csproj" -c Debug \
    --no-build --no-restore --disable-build-servers --nologo "${test_selection[@]}"
assert_log_contains "$test_log_root/tunit-no-build.log" 'Passed!'
if [[ "$test_collectors" == true ]]; then
  check_test_counts "$test_log_root/tunit-no-build.log" passing
  check_test_payload verify passing
fi
cat > "$test_root/Tests.cs" <<'EOF'
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

public sealed class Tests
{
    [Test]
    public async Task AnswerIsFortyTwo()
    {
        await Assert.That(42).IsEqualTo(43);
    }
}
EOF
run_log "$test_log_root/tunit-failing-build.log" \
  dotnet build "$test_root/RuntimeHostTests.csproj" -c Debug --no-restore \
    --disable-build-servers --nologo "${test_selection[@]}"
if [[ "$test_collectors" == true ]]; then
  cp "$test_root/Tests.cs" "$test_log_root/failing.Tests.cs"
  check_test_payload snapshot failing
fi
if dotnet test "$test_root/RuntimeHostTests.csproj" -c Debug \
    --no-build --no-restore --disable-build-servers --nologo "${test_selection[@]}" \
    > "$test_log_root/tunit-failing-test.log" 2>&1; then
  echo "The failing TUnit canary unexpectedly passed" >&2
  exit 1
fi
assert_log_contains "$test_log_root/tunit-failing-test.log" 'Failed!'
assert_log_contains "$test_log_root/tunit-failing-test.log" 'AnswerIsFortyTwo'
if [[ "$test_collectors" == true ]]; then
  check_test_counts "$test_log_root/tunit-failing-test.log" failing
  check_test_payload verify failing
  run_log "$test_log_root/assets-after.log" python3 "$source_root/eng/verify-managed-candidate-assets.py" \
    --assets "$test_root/obj/project.assets.json" --sdk-evaluation "$test_log_root/sdk-evaluation.json" \
    --packages-root "$package_cache_root" --producer-manifest "$producer_manifest" \
    --candidate-version "$version" --released-baseline-version "$host_tools_version" \
    --output "$test_log_root/assets-after.json"
fi
done
if [[ "$test_collectors" == true ]]; then
  python3 - "$work_root" "$source_root" "$producer_manifest" <<'PY'
import hashlib
import json
import re
import sys
from pathlib import Path
root, source, producer = map(Path, sys.argv[1:])
def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
runner = source / 'eng/qualify-sdk-consumers.sh'
assert digest(runner) == digest(root / 'qualified-runner.sh')
manifest = json.loads(producer.read_text())
for package in manifest['packages']:
    assert digest(producer.parent / f"{package['id']}.{package['version']}.nupkg") == package['sha256']
cells = []
for collector in ['Compact', 'NetWasm']:
    logs = root / ('test-' + collector)
    before = json.loads((logs / 'assets-before.json').read_text())
    after = json.loads((logs / 'assets-after.json').read_text())
    assert before == after
    stages = {}
    for name in ['tunit-test', 'tunit-no-build', 'tunit-failing-test']:
        stages[name] = {key: int(value) for key, value in re.findall(
            r'\b(Failed|Passed|Skipped|Total):\s*(\d+)', (logs / (name + '.log')).read_text())}
    for phase in ['passing', 'failing']:
        payload = json.loads((logs / (phase + '-payload.json')).read_text())
        assert all(digest(logs / (phase + '-artifacts') / path) == expected
                   for path, expected in payload.items())
    bridge = next(package for package in before['packages'] if package['id'] == 'netwasm.testing.vstest')
    cells.append({'collector': collector, 'runtime': json.loads((logs / 'runtime.json').read_text()),
                  'testBridge': bridge, 'stages': stages, 'passed': True})
(root / 'qualification.json').write_text(json.dumps({
    'producerSha256': digest(producer), 'runnerSha256': digest(runner),
    'candidateVersion': manifest['candidateVersion'], 'cells': cells, 'passed': True,
}, indent=2))
PY
  printf 'Executable test collectors PASS\n'
  exit 0
fi
fi

if [[ "$skip_test_consumers" == false ]]; then
adapter_project="$source_root/tests/NetWasm.Testing.VSTest.Tests.Adapter/NetWasm.Testing.VSTest.Tests.Adapter.csproj"
adapter_feed="$consumer_root/vstest-adapter-packages"
mkdir -p "$adapter_feed"
run_log "$work_root/vstest-adapter-restore.log" \
  dotnet restore "$adapter_project" \
    --configfile "$work_root/NuGet.Candidate.Config" \
    --disable-build-servers --nologo
run_log "$work_root/vstest-adapter-pack.log" \
  dotnet pack "$adapter_project" -c Release --no-restore \
    --disable-build-servers --nologo -o "$adapter_feed"
[[ -f "$adapter_feed/NetWasm.Testing.VSTest.Tests.Adapter.0.1.0-preview.2.nupkg" ]] || {
  echo "The qualification-only VSTest adapter package is missing" >&2
  exit 1
}
dotnet_adapter_feed="$adapter_feed"
if command -v cygpath >/dev/null 2>&1; then
  dotnet_adapter_feed="$(cygpath -w "$adapter_feed")"
fi
cat > "$work_root/NuGet.WithVSTest.Config" <<EOF
<configuration>
  <packageSources>
    <clear />
    <add key="candidate" value="$dotnet_package_root" />
    <add key="qualification-adapter" value="$dotnet_adapter_feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
  </packageSources>
</configuration>
EOF
vstest_root="$consumer_root/generic-vstest"
vstest_project="$vstest_root/GenericVSTest.csproj"
mkdir -p "$vstest_root"
cp "$app_root/global.json" "$vstest_root/global.json"
cat > "$vstest_project" <<EOF
<Project Sdk="NetWasm.Sdk/${version}">
  <PropertyGroup>
    <TargetFramework>${app_target_framework}</TargetFramework>
    <OutputType>Exe</OutputType>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="NetWasm.Testing.VSTest" Version="$version" PrivateAssets="all" />
    <PackageReference Include="NetWasm.Testing.VSTest.Tests.Adapter" Version="0.1.0-preview.2" PrivateAssets="all" />
  </ItemGroup>
</Project>
EOF
cat > "$vstest_root/Program.cs" <<'EOF'
public static class Program
{
    public static int Main()
    {
        System.Console.WriteLine("The test program ran.");
        return 0;
    }
}
EOF
run_log "$work_root/vstest-restore.log" \
  dotnet restore "$vstest_project" \
    --configfile "$work_root/NuGet.WithVSTest.Config" \
    --disable-build-servers --nologo
run_log "$work_root/vstest-test.log" \
  dotnet test "$vstest_project" -c Debug --no-restore \
    --disable-build-servers --nologo --logger 'console;verbosity=detailed'
assert_log_contains "$work_root/vstest-test.log" 'Test Run Successful.'
assert_log_contains "$work_root/vstest-test.log" 'The test program ran.'
run_log "$work_root/vstest-no-build.log" \
  dotnet test "$vstest_project" -c Debug --no-build --no-restore \
    --disable-build-servers --nologo --list-tests
assert_log_contains "$work_root/vstest-no-build.log" 'NetWasm.GenericVSTest.Contract'
cat > "$vstest_root/Program.cs" <<'EOF'
public static class Program
{
    public static int Main() => throw new System.InvalidOperationException("The test program failed.");
}
EOF
expect_failure_contains "$work_root/vstest-failing-test.log" 'Failed!' \
  dotnet test "$vstest_project" -c Debug --no-restore --disable-build-servers --nologo
assert_log_contains "$work_root/vstest-failing-test.log" 'The test program failed.'
assert_log_contains "$work_root/vstest-failing-test.log" 'NetWasm.GenericVSTest.Contract'
fi

# Publish every template boundary from the candidate packages on this host.
# A WIT worker reads its WIT package by listing directories, which failed on
# Windows (#90); the time zone app runs from the packaged zone closure.
if [[ "$test_collectors" == false ]]; then
  create_consumer() {
    local name="$1"
    shift
    (cd "$work_root" && run_log "$work_root/$name-create.log" \
      dotnet new netwasm-app -n "$name" -o "$consumer_root/$name" "$@")
    cp "$app_root/global.json" "$consumer_root/$name/global.json"
  }
  require_file() {
    [[ -f "$1" ]] || { echo "Expected published file is missing: $1" >&2; exit 1; }
  }

  # Bodies longer than one write, through a real server: it says that a response is sent while it still reads the body.
  qualify_served_bodies() {
    local service="$consumer_root/Service" port=$((20000 + RANDOM % 20000)) server path received
    cat > "$service/ServiceExports.cs" <<'EOF'
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Service;

public static partial class ServiceExports
{
    public static async partial Task<HttpResponseMessage> Handle(HttpRequestMessage request) =>
        new(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsolutePath switch
            {
                "/echo" => new StreamContent(await request.Content!.ReadAsStreamAsync()),
                "/bytes" => new ByteArrayContent(new byte[100_000]),
                "/fails" => new StreamContent(new FailingStream()),
                _ => new StreamContent(new MemoryStream(new byte[100_000])),
            },
        };

    private sealed class FailingStream() : MemoryStream(new byte[50_000])
    {
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Position < Length ? base.ReadAsync(buffer, offset, count, cancellationToken) : throw new IOException("gone");
    }
}
EOF
    (cd "$service" && run_log "$work_root/serverless-publish.log" \
      dotnet publish Service.csproj -c Release -o publish --disable-build-servers --nologo)
    wasmtime serve -Sp3 -Scli --addr "127.0.0.1:$port" "$service/publish/Service.wasm" > "$work_root/serve.log" 2>&1 &
    server=$!
    for _ in $(seq 1 240); do (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null && break; sleep 0.25; done
    head -c 1000000 /dev/urandom > "$work_root/sent.bin"
    for path in bytes stream bytes stream; do
      received="$(curl -s -m 60 -o /dev/null -w '%{http_code} %{size_download}' "http://127.0.0.1:$port/$path")" || received+=" cut"
      [[ "$received" = "200 100000" ]] || { echo "/$path answered '$received'" >&2; kill "$server"; exit 1; }
    done
    curl -sf -m 60 --data-binary "@$work_root/sent.bin" -o "$work_root/echoed.bin" "http://127.0.0.1:$port/echo" &&
      cmp "$work_root/sent.bin" "$work_root/echoed.bin" || { echo "/echo changed its body" >&2; kill "$server"; exit 1; }
    if curl -s -m 60 -o /dev/null "http://127.0.0.1:$port/fails"; then
      echo "A body that failed halfway looked complete." >&2; kill "$server"; exit 1
    fi
    kill "$server"; wait "$server" 2>/dev/null || true
  }

  qualify_barebones_components() {
    local port=$((20000 + RANDOM % 20000)) server answered
    answered="$(wasmtime run -Sp3 "$consumer_root/BarebonesComponent/publish/BarebonesComponent.wasm")"
    [[ "$answered" = 42 ]] || { echo "The barebones component printed '$answered'" >&2; exit 1; }
    wasmtime serve -Sp3 -Scli --addr "127.0.0.1:$port" "$consumer_root/BarebonesHttp/publish/BarebonesHttp.wasm" \
      > "$work_root/barebones-serve.log" 2>&1 &
    server=$!
    for _ in $(seq 1 240); do (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null && break; sleep 0.25; done
    # Requests that overlap each get the whole answer.
    answered="$(seq 40 | xargs -P 8 -I{} curl -s -m 60 "http://127.0.0.1:$port/{}" | sort | uniq -c | tr -s ' ')" || answered+=" failed"
    kill "$server"; wait "$server" 2>/dev/null || true
    [[ "$answered" = " 40 Hello from barebones C#" ]] || { echo "The barebones handler answered '$answered'" >&2; exit 1; }
  }

  create_consumer WitWorker --worker wit
  (cd "$consumer_root/WitWorker" && run_log "$work_root/wit-worker-publish.log" \
    dotnet publish WitWorker.csproj -c Release --disable-build-servers --nologo)
  require_file "$consumer_root/WitWorker/bin/Release/$app_target_framework/publish/browser/WitWorker.worker-client.mjs"

  # The JSExport worker, whose module the compiler checks by name.
  create_consumer HostWorker --host worker
  (cd "$consumer_root/HostWorker" && run_log "$work_root/host-worker-publish.log" \
    dotnet publish HostWorker.csproj -c Release --disable-build-servers --nologo)
  require_file "$consumer_root/HostWorker/bin/Release/$app_target_framework/publish/browser/HostWorker.worker-client.mjs"

  # The serverless template: its world is not the one a Debug command builds against.
  (cd "$work_root" && run_log "$work_root/serverless-create.log" \
    dotnet new netwasm-serverless -n Service -o "$consumer_root/Service")
  cp "$app_root/global.json" "$consumer_root/Service/global.json"
  (cd "$consumer_root/Service" && run_log "$work_root/serverless-build-debug.log" \
    dotnet build Service.csproj -c Debug --disable-build-servers --nologo)
  require_file "$consumer_root/Service/bin/Debug/$app_target_framework/Service.wasm"
  if command -v wasmtime >/dev/null 2>&1; then
    qualify_served_bodies
  elif [[ "${NETWASM_QUALIFY_REQUIRE_WASMTIME:-}" = 1 ]]; then
    echo "The service's responses need wasmtime on the PATH." >&2
    exit 1
  fi

  # The barebones template, from its restore to its module's results: dotnet run starts run.mjs in the host tools' Node.js.
  (cd "$work_root" && run_log "$work_root/barebones-create.log" \
    dotnet new netwasm-barebones -n Barebones -o "$consumer_root/Barebones")
  cp "$app_root/global.json" "$consumer_root/Barebones/global.json"
  (cd "$consumer_root/Barebones" && run_log "$work_root/barebones-publish.log" \
    dotnet publish Barebones.csproj -c Release --disable-build-servers --nologo)
  require_file "$consumer_root/Barebones/bin/Release/$app_target_framework/publish/Barebones.wasm"
  (cd "$consumer_root/Barebones" && run_log "$work_root/barebones-run.log" \
    dotnet run -c Release --no-build)
  assert_log_contains "$work_root/barebones-run.log" 'add(2, 40) = 42'
  assert_log_contains "$work_root/barebones-run.log" 'sum(1,2,3,4) = 10'

  # new and Delete call the allocator that the runtime pack brings, and Math the pack's musl. A Debug build overwrites what it frees, and a Release build does not.
  cat > "$consumer_root/Barebones/Objects.cs" <<'EOF'
using System.Runtime.InteropServices;

public sealed class Node
{
    public static int Deleted;
    public int First, Second, Value;
    ~Node() { Deleted++; }
}

public static class Objects
{
    [UnmanagedCallersOnly(EntryPoint = "deleted")]
    public static int Deleted(int value)
    {
        Node node = new Node { Value = value };
        int before = node.Value;
        node.Delete();
        return before == value && Node.Deleted == 1 ? node.Value : 0;
    }

    [UnmanagedCallersOnly(EntryPoint = "sine")]
    public static double Sine(double angle) => System.Math.Sin(angle);
}
EOF
  for configuration in Debug Release; do
    (cd "$consumer_root/Barebones" && run_log "$work_root/barebones-objects-$configuration.log" \
      dotnet publish Barebones.csproj -c $configuration -p:ImplicitUsings=disable -o "objects/$configuration" --disable-build-servers --nologo)
    run_log "$work_root/barebones-deleted-$configuration.log" "$node_override" --input-type=module -e \
      'import { readFile } from "node:fs/promises";
       const { instance } = await WebAssembly.instantiate(await readFile(process.argv[1]));
       console.log(`deleted: ${instance.exports.deleted(1234)}`, `sine: ${instance.exports.sine(0.5)}`);' "$consumer_root/Barebones/objects/$configuration/Barebones.wasm"
  done
  assert_log_contains "$work_root/barebones-deleted-Debug.log" 'deleted: -572662307 sine: 0.479425538604203'
  assert_log_contains "$work_root/barebones-deleted-Release.log" 'deleted: 1234 sine: 0.479425538604203'
  # A project may take the namespace of Delete out again.
  sed -i.kept 's#</Project>#  <ItemGroup><Using Remove="NetWasm" /></ItemGroup>\n</Project>#' "$consumer_root/Barebones/Barebones.csproj"
  if (cd "$consumer_root/Barebones" &&
      dotnet build Barebones.csproj -c Debug --disable-build-servers --nologo) > "$work_root/barebones-using.log" 2>&1; then
    echo "A barebones project without the namespace NetWasm found Delete." >&2
    exit 1
  fi
  assert_log_contains "$work_root/barebones-using.log" CS1061
  mv "$consumer_root/Barebones/Barebones.csproj.kept" "$consumer_root/Barebones/Barebones.csproj"

  # A barebones library as a package, in a barebones program. A package that only has a build for .NET is an error.
  mkdir -p "$consumer_root/BarebonesLibrary" "$consumer_root/barebones-packages"
  cp "$app_root/global.json" "$consumer_root/BarebonesLibrary/global.json"
  cat > "$consumer_root/BarebonesLibrary/BarebonesLibrary.csproj" <<EOF
<Project Sdk="NetWasm.Sdk/$version">
  <PropertyGroup>
    <TargetFramework>$app_target_framework</TargetFramework>
    <OutputType>Library</OutputType>
    <NetWasmBarebones>true</NetWasmBarebones>
  </PropertyGroup>
</Project>
EOF
  echo 'namespace BarebonesLibrary; public static class Library { public static int Twice(int value) => value * 2; }' \
    > "$consumer_root/BarebonesLibrary/Library.cs"
  (cd "$consumer_root/BarebonesLibrary" && run_log "$work_root/barebones-pack.log" \
    dotnet pack BarebonesLibrary.csproj -c Release -p:Version=$version -o "$consumer_root/barebones-packages" --disable-build-servers --nologo)
  cat > "$consumer_root/Barebones/Packaged.cs" <<'EOF'
public static class Packaged
{
    [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "twice")]
    public static int Twice(int value) => BarebonesLibrary.Library.Twice(value);
}
EOF
  cp "$consumer_root/Barebones/Barebones.csproj" "$consumer_root/Barebones/Barebones.csproj.kept"
  # With slashes, as sed takes a Windows path's backslashes for escapes.
  sed -i.before "s#</Project>#  <PropertyGroup><RestoreAdditionalProjectSources>${consumer_root//\\//}/barebones-packages</RestoreAdditionalProjectSources></PropertyGroup>\n  <ItemGroup><PackageReference Include=\"BarebonesLibrary\" Version=\"$version\" /></ItemGroup>\n</Project>#" "$consumer_root/Barebones/Barebones.csproj"
  (cd "$consumer_root/Barebones" && run_log "$work_root/barebones-package.log" \
    dotnet publish Barebones.csproj -c Release -o packaged --disable-build-servers --nologo)
  run_log "$work_root/barebones-packaged.log" "$node_override" --input-type=module -e \
    'import { readFile } from "node:fs/promises";
     const { instance } = await WebAssembly.instantiate(await readFile(process.argv[1]));
     console.log(`twice: ${instance.exports.twice(21)}`);' "$consumer_root/Barebones/packaged/Barebones.wasm"
  assert_log_contains "$work_root/barebones-packaged.log" 'twice: 42'
  sed -i.before 's#</Project>#  <ItemGroup><PackageReference Include="Microsoft.Extensions.Primitives" Version="10.0.0" /></ItemGroup>\n</Project>#' "$consumer_root/Barebones/Barebones.csproj"
  if (cd "$consumer_root/Barebones" &&
      dotnet build Barebones.csproj -c Release --disable-build-servers --nologo) > "$work_root/barebones-unusable.log" 2>&1; then
    echo "A barebones project took a package that is built for .NET." >&2
    exit 1
  fi
  assert_log_contains "$work_root/barebones-unusable.log" "can't use the package Microsoft.Extensions.Primitives"
  mv "$consumer_root/Barebones/Barebones.csproj.kept" "$consumer_root/Barebones/Barebones.csproj"
  rm "$consumer_root/Barebones/Packaged.cs"

  # As a component, and the sample that answers HTTP requests.
  (cd "$work_root" && run_log "$work_root/barebones-component-create.log" \
    dotnet new netwasm-barebones --component -n BarebonesComponent -o "$consumer_root/BarebonesComponent")
  cp -R "$source_root/samples/barebones-http" "$consumer_root/BarebonesHttp"
  # In the repository the root's global.json names the SDK's version.
  sed -i.kept "s#Sdk=\"NetWasm.Sdk\"#Sdk=\"NetWasm.Sdk/$version\"#" "$consumer_root/BarebonesHttp/BarebonesHttp.csproj"
  for project in BarebonesComponent BarebonesHttp; do
    cp "$app_root/global.json" "$consumer_root/$project/global.json"
    (cd "$consumer_root/$project" && run_log "$work_root/$project-publish.log" \
      dotnet publish "$project.csproj" -c Release -o publish --disable-build-servers --nologo)
    require_file "$consumer_root/$project/publish/$project.wasm"
  done
  # A component has no host functions of its own: an import from env is named, and the build fails.
  if (cd "$consumer_root/BarebonesComponent" && cp Wasi.cs ../Wasi.cs.kept &&
      sed 's#"wasi:cli/stdout@[^"]*"#"env"#' ../Wasi.cs.kept > Wasi.cs &&
      dotnet build BarebonesComponent.csproj -c Debug --disable-build-servers --nologo) > "$work_root/barebones-import.log" 2>&1; then
    echo "A barebones component that imports from env was built." >&2
    exit 1
  fi
  assert_log_contains "$work_root/barebones-import.log" "is imported from 'env', which is no WIT interface"
  mv "$consumer_root/Wasi.cs.kept" "$consumer_root/BarebonesComponent/Wasi.cs"
  if command -v wasmtime >/dev/null 2>&1; then
    qualify_barebones_components
  elif [[ "${NETWASM_QUALIFY_REQUIRE_WASMTIME:-}" = 1 ]]; then
    echo "The barebones components need wasmtime on the PATH." >&2
    exit 1
  fi

  # A raw program gets its arguments and waits for a timer, by dotnet run and by Node.js.
  create_consumer RawProgram
  cat > "$consumer_root/RawProgram/Program.cs" <<'EOF'
using System;
using System.Threading.Tasks;

await Task.Delay(1);
Console.WriteLine(string.Join('|', args));
Console.WriteLine(42);
EOF
  (cd "$consumer_root/RawProgram" && run_log "$work_root/raw-program-publish.log" \
    dotnet publish RawProgram.csproj -c Release --disable-build-servers --nologo -v:normal \
      -p:NetWasmRawWasm=true -o "$consumer_root/publish/raw-program")
  assert_run_42 "$work_root/raw-program-run.log" \
    --project "$consumer_root/RawProgram/RawProgram.csproj" -c Release --no-build \
    -p:NetWasmRawWasm=true -- first "two words"
  assert_log_contains "$work_root/raw-program-run.log" 'first|two words'
  run_log "$work_root/raw-program-node.log" \
    "$node_override" "$consumer_root/publish/raw-program/netwasm.host.mjs" first "two words"
  assert_log_contains "$work_root/raw-program-node.log" 'first|two words'
  assert_log_contains "$work_root/raw-program-node.log" 42

  # NetWasmWit items generate bindings during the build, here in a library:
  # a WIT file and a WIT package directory with its deps, both under paths with
  # spaces, which the generator receives as quoted arguments on every host.
  wit_root="$consumer_root/wit bindings"
  mkdir -p "$wit_root/host api" "$wit_root/wit packages/deps"
  cp "$app_root/global.json" "$wit_root/global.json"
  printf '<Project Sdk="NetWasm.Sdk/%s">\n  <PropertyGroup>\n    <TargetFramework>%s</TargetFramework>\n' \
    "$version" "$app_target_framework" > "$wit_root/WitBindings.csproj"
  cat >> "$wit_root/WitBindings.csproj" <<'EOF'
    <OutputType>Library</OutputType>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <NetWasmWit Include="host api/world.wit" Namespace="Consumer.Host" Accessibility="Internal" />
    <NetWasmWit Include="wit packages/" World="app" />
  </ItemGroup>
</Project>
EOF
  cat > "$wit_root/host api/world.wit" <<'EOF'
package consumer:host;

world host-world {
	type count = u32;

	resource counter {
		constructor(start: count);
		increment: func() -> count;
	}

	import make-counter: func(start: count) -> counter;
	export run: func() -> count;
}
EOF
  cat > "$wit_root/wit packages/main.wit" <<'EOF'
package consumer:app;

world app {
	import consumer:math/ops;
}
EOF
  cat > "$wit_root/wit packages/deps/math.wit" <<'EOF'
package consumer:math;

interface ops {
	add: func(left: u32, right: u32) -> u32;
}
EOF
  cat > "$wit_root/Run.cs" <<'EOF'
namespace Consumer.Host;

internal static partial class HostWorldExports
{
    public static partial uint Run()
    {
        using var counter = HostWorldImports.CreateCounter(1);
        return HostWorldImports.Increment(counter) + NetWasm.Wit.Consumer.App.OpsImports.Add(1, 2);
    }
}
EOF
  (cd "$wit_root" && run_log "$work_root/wit-bindings-build.log" \
    dotnet build WitBindings.csproj -c Release --disable-build-servers --nologo)
  grep -Fqi 'NetWasm.HostTools.' "$wit_root/obj/project.assets.json" || {
    echo "A library with NetWasmWit items did not restore the host tools" >&2
    exit 1
  }
  wit_bindings="$wit_root/obj/Release/$app_target_framework/netwasm/wit-bindings"
  require_file "$wit_bindings/world.wit.g.cs"
  require_file "$wit_bindings/wit packages.g.cs"
  grep -Fq 'internal static partial class HostWorldImports' "$wit_bindings/world.wit.g.cs" || {
    echo "NetWasmWit Namespace or Accessibility metadata was not applied" >&2
    exit 1
  }

  create_consumer PageModule --host page
  # A JSExport in a referenced library is exported like the application's own.
  exports_root="$consumer_root/PageExports"
  mkdir -p "$exports_root"
  cp "$app_root/global.json" "$exports_root/global.json"
  printf '<Project Sdk="NetWasm.Sdk/%s">\n  <PropertyGroup>\n    <TargetFramework>%s</TargetFramework>\n' \
    "$version" "$app_target_framework" > "$exports_root/PageExports.csproj"
  cat >> "$exports_root/PageExports.csproj" <<'EOF'
    <OutputType>Library</OutputType>
    <Nullable>enable</Nullable>
    <IsPublishable Condition="'$(PageExportsPublishable)' != ''">$(PageExportsPublishable)</IsPublishable>
  </PropertyGroup>
</Project>
EOF
  cat > "$exports_root/LibraryExports.cs" <<'EOF'
using System.Runtime.InteropServices.JavaScript;

public static partial class LibraryExports
{
    [JSExport("libraryCallback")]
    public static void LibraryCallback(float width, float height)
    {
    }
}
EOF
  python3 - "$consumer_root/PageModule/PageModule.csproj" <<'PY'
import sys
from pathlib import Path

project = Path(sys.argv[1])
text = project.read_text(encoding="utf-8")
assert text.count("</Project>") == 1
text = text.replace("</Project>", "  <ItemGroup>\n    <ProjectReference Include=\"../PageExports/PageExports.csproj\" />\n  </ItemGroup>\n</Project>")
project.write_text(text, encoding="utf-8")
PY
  (cd "$consumer_root/PageModule" && run_log "$work_root/page-module-publish.log" \
    dotnet publish PageModule.csproj -c Release --disable-build-servers --nologo)
  page_publish="$consumer_root/PageModule/bin/Release/$app_target_framework/publish/browser"
  # A solution publishes every publishable project (issue #143): the library
  # publishes as a .NET class library, staging nothing, and the page stages
  # its deployment without the library's assembly, which its module holds. A
  # library with IsPublishable=false is skipped, and so are a page and a
  # console application with IsPublishable=false (issue #163): NetWasm's
  # publish hooks, which MSBuild runs even when IsPublishable skips Publish,
  # do nothing for them.
  create_consumer SettingsPage --host page
  create_consumer QuietConsole
  for unpublished in SettingsPage QuietConsole; do
    python3 - "$consumer_root/$unpublished/$unpublished.csproj" <<'PY'
import sys
from pathlib import Path

project = Path(sys.argv[1])
text = project.read_text(encoding="utf-8")
assert text.count("</PropertyGroup>") >= 1
text = text.replace("</PropertyGroup>", "  <IsPublishable>false</IsPublishable>\n  </PropertyGroup>", 1)
project.write_text(text, encoding="utf-8")
PY
  done
  solution_root="$consumer_root/page-solution"
  mkdir -p "$solution_root"
  cp "$app_root/global.json" "$solution_root/global.json"
  cat > "$solution_root/PageSolution.slnx" <<'EOF'
<Solution>
  <Project Path="../PageModule/PageModule.csproj" />
  <Project Path="../PageExports/PageExports.csproj" />
  <Project Path="../SettingsPage/SettingsPage.csproj" />
  <Project Path="../QuietConsole/QuietConsole.csproj" />
</Solution>
EOF
  assert_unpublished() {
    local name
    for name in SettingsPage QuietConsole; do
      if [[ -d "$consumer_root/$name/bin/Release/$app_target_framework/publish" ]] &&
          [[ -n "$(find "$consumer_root/$name/bin/Release/$app_target_framework/publish" -type f)" ]]; then
        echo "$name, which sets IsPublishable=false, published files" >&2
        exit 1
      fi
    done
  }
  for publishable in true false; do
    rm -rf "$consumer_root/PageModule/bin" "$consumer_root/PageExports/bin" \
      "$consumer_root/SettingsPage/bin" "$consumer_root/QuietConsole/bin"
    (cd "$solution_root" && run_log "$work_root/page-solution-publish-$publishable.log" \
      dotnet publish PageSolution.slnx -c Release --disable-build-servers --nologo \
        -p:PageExportsPublishable=$publishable)
    require_file "$page_publish/PageModule.mjs"
    assert_unpublished
    if [[ -n "$(find "$consumer_root/PageModule/bin/Release/$app_target_framework/publish" \( -name '*.dll' -o -name '*.pdb' \))" ]]; then
      echo "The page's publish holds managed assemblies" >&2
      exit 1
    fi
    if [[ -d "$consumer_root/PageExports/bin/Release/$app_target_framework/publish" ]] &&
        [[ -n "$(find "$consumer_root/PageExports/bin/Release/$app_target_framework/publish" -type f)" ]]; then
      echo "The library's publish staged files" >&2
      exit 1
    fi
  done
  # Publishing one alone does nothing and succeeds, as for any .NET project
  # with IsPublishable=false, including for the browser and with --no-build
  # after a build; IsPublishable=true publishes it on purpose.
  for unpublished in SettingsPage QuietConsole; do
    (cd "$consumer_root/$unpublished" && run_log "$work_root/$unpublished-publish.log" \
      dotnet publish "$unpublished.csproj" -c Release --disable-build-servers --nologo)
    (cd "$consumer_root/$unpublished" && run_log "$work_root/$unpublished-build.log" \
      dotnet build "$unpublished.csproj" -c Release --disable-build-servers --nologo)
    (cd "$consumer_root/$unpublished" && run_log "$work_root/$unpublished-publish-no-build.log" \
      dotnet publish "$unpublished.csproj" -c Release --no-build --disable-build-servers --nologo \
        -p:NetWasmPublishTarget=browser)
  done
  assert_unpublished
  (cd "$consumer_root/SettingsPage" && run_log "$work_root/SettingsPage-publish-on-purpose.log" \
    dotnet publish SettingsPage.csproj -c Release --disable-build-servers --nologo -p:IsPublishable=true)
  require_file "$consumer_root/SettingsPage/bin/Release/$app_target_framework/publish/browser/SettingsPage.mjs"
  rm -rf "$consumer_root/PageModule/bin" "$consumer_root/PageExports/bin" "$consumer_root/SettingsPage/bin"
  (cd "$consumer_root/PageModule" && run_log "$work_root/page-module-publish-again.log" \
    dotnet publish PageModule.csproj -c Release --disable-build-servers --nologo)
  require_file "$page_publish/PageModule.mjs"
  # dotnet run serves what dotnet publish produces (issue #140): a page module
  # and a WIT worker publish their page to a staging directory and serve it on
  # localhost, and a library names what to run instead.
  serve_with_dotnet_run() {
    local project_dir="$1" module="$2" log="$3"
    python3 - "$project_dir" "$module" "$log" <<'PY'
import os
import re
import signal
import subprocess
import sys
import time
import urllib.request

project, module, log_path = sys.argv[1:4]
windows = os.name == "nt"
with open(log_path, "w", encoding="utf-8") as log:
    process = subprocess.Popen(
        ["dotnet", "run", "-c", "Release", "--disable-build-servers", "--", "--port", "0"],
        cwd=project, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
        creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if windows else 0, start_new_session=not windows)
    try:
        url = None
        deadline = time.monotonic() + 900
        for line in process.stdout:
            log.write(line)
            match = re.match(r"Now listening on: (http://localhost:\d+/)$", line.strip())
            if match:
                url = match.group(1).replace("localhost", "127.0.0.1")
                break
            if time.monotonic() > deadline:
                break
        if url is None:
            raise SystemExit(f"dotnet run did not serve {project}; see {log_path}")
        for path, media_type in (("", "text/html"), (module, "text/javascript")):
            with urllib.request.urlopen(url + path, timeout=60) as response:
                if response.status != 200 or not response.headers["content-type"].startswith(media_type):
                    raise SystemExit(f"{url + path} answered {response.status} {response.headers['content-type']}")
                if not response.read():
                    raise SystemExit(f"{url + path} is empty")
    finally:
        if windows:
            subprocess.run(["taskkill", "/F", "/T", "/PID", str(process.pid)], capture_output=True)
        else:
            os.killpg(process.pid, signal.SIGTERM)
        process.wait(timeout=60)
PY
  }
  serve_with_dotnet_run "$consumer_root/PageModule" "browser/PageModule.mjs" "$work_root/page-module-run.log"
  # A page that sets IsPublishable=false still runs: run stages it on purpose.
  serve_with_dotnet_run "$consumer_root/SettingsPage" "browser/SettingsPage.mjs" "$work_root/settings-page-run.log"
  serve_with_dotnet_run "$consumer_root/WitWorker" "browser/WitWorker.worker-client.mjs" "$work_root/wit-worker-run.log"
  if (cd "$exports_root" && dotnet run --disable-build-servers > "$work_root/library-run.log" 2>&1); then
    echo "dotnet run on a library succeeded" >&2
    exit 1
  fi
  grep -Fq "NWSDK018" "$work_root/library-run.log" || {
    echo "dotnet run on a library did not report NWSDK018" >&2
    exit 1
  }
  require_file "$page_publish/PageModule.d.mts"
  for published in "$page_publish/PageModule.mjs" "$page_publish/PageModule.d.mts"; do
    grep -Fq 'libraryCallback' "$published" || {
      echo "A referenced library's JSExport is missing from $published" >&2
      exit 1
    }
  done
  # The page's host is generated for its program and carries only what the
  # program uses (issue #121): this page links no filesystem, network or clock
  # interface. A ceiling, not a pin (about 39,000 bytes when set), so hosting
  # changes need not update it; a WASI provider catalog or a file system crosses it.
  page_host_bytes="$(wc -c < "$page_publish/netwasm.page.mjs" | tr -d ' ')"
  if (( page_host_bytes > 45000 )); then
    echo "The page host is $page_host_bytes bytes, over the 45000-byte ceiling" >&2
    exit 1
  fi
  # The browser checks the files' digests, so the host has no SHA-256 in JavaScript, which starts with this constant.
  if grep -Eiq '1116352408|0x428a2f98' "$page_publish/netwasm.page.mjs"; then
    echo "The page host contains the JavaScript SHA-256" >&2
    exit 1
  fi
  if grep -q '^  ' "$page_publish/netwasm.page.mjs"; then
    echo "The Release page host is not minified" >&2
    exit 1
  fi
  # The host has what the program uses, so nothing that describes the program to a host is published beside it.
  for unread in PageModule.raw-adapter.mjs interop.json runtime-layout.json; do
    if [[ -e "$page_publish/$unread" ]]; then
      echo "The page publishes $unread, which its host does not read" >&2
      exit 1
    fi
  done

  create_consumer ZoneApp
  cat > "$consumer_root/ZoneApp/Program.cs" <<'EOF'
var zone = System.TimeZoneInfo.Local;
var instant = new System.DateTime(2026, 1, 15, 0, 0, 0, System.DateTimeKind.Utc);
System.Console.WriteLine($"{zone.Id} {System.TimeZoneInfo.ConvertTimeFromUtc(instant, zone):yyyy-MM-dd HH:mm}");
EOF
  python3 - "$consumer_root/ZoneApp/ZoneApp.csproj" <<'PY'
import sys
from pathlib import Path

project = Path(sys.argv[1])
text = project.read_text(encoding="utf-8")
assert text.count("</PropertyGroup>") == 1
text = text.replace("</PropertyGroup>", "  <NetWasmTimeZoneMode>Selected</NetWasmTimeZoneMode>\n  </PropertyGroup>\n"
                    "  <ItemGroup>\n    <NetWasmTimeZone Include=\"Australia/Melbourne\" />\n  </ItemGroup>")
project.write_text(text, encoding="utf-8")
PY
  # Pass TZ through dotnet run: Git Bash on Windows drops a TZ such as
  # Australia/Melbourne from the environment of native programs.
  (cd "$consumer_root/ZoneApp" && run_log "$work_root/zone-app-run.log" \
    dotnet run --project ZoneApp.csproj --disable-build-servers -e TZ=Australia/Melbourne)
  zone_output="$(tr -d '\r' < "$work_root/zone-app-run.log" | tail -n 1)"
  if [[ "$zone_output" != "Australia/Melbourne 2026-01-15 11:00" ]]; then
    cat "$work_root/zone-app-run.log" >&2
    echo "Unexpected time zone output: $zone_output" >&2
    exit 1
  fi
  # A zone the build did not select has no data, so local time is UTC, as desktop .NET falls back when TZ names a
  # zone it cannot find.
  (cd "$consumer_root/ZoneApp" && run_log "$work_root/zone-app-unselected.log" \
    dotnet run --project ZoneApp.csproj --no-build --disable-build-servers -e TZ=Asia/Tokyo)
  zone_output="$(tr -d '\r' < "$work_root/zone-app-unselected.log" | tail -n 1)"
  if [[ "$zone_output" != "UTC 2026-01-15 00:00" ]]; then
    cat "$work_root/zone-app-unselected.log" >&2
    echo "Unexpected time zone output for an unselected zone: $zone_output" >&2
    exit 1
  fi

  # A module initializer runs once, before Main, as on desktop .NET, and may wait as Main may: it
  # writes to the console and reads a type name from the program's sidecar. jco traps any wait while
  # it instantiates a component, so the initializer runs in wasi:cli/run, here an async Main's.
  create_consumer InitializerApp
  cat > "$consumer_root/InitializerApp/Program.cs" <<'EOF'
await System.Threading.Tasks.Task.Yield();
System.Console.WriteLine($"main {Startup.Runs}");

internal static class Startup
{
    internal static int Runs;

#pragma warning disable CA2255 // A module initializer in an application is what this consumer checks.
    [System.Runtime.CompilerServices.ModuleInitializer]
#pragma warning restore CA2255
    internal static void Initialize()
    {
        Runs++;
        System.Console.WriteLine($"initializer {typeof(Startup).FullName}");
    }
}
EOF
  (cd "$consumer_root/InitializerApp" && run_log "$work_root/initializer-app-run.log" \
    dotnet run --project InitializerApp.csproj --disable-build-servers)
  initializer_output="$(tr -d '\r' < "$work_root/initializer-app-run.log" | tail -n 2)"
  if [[ "$initializer_output" != $'initializer Startup\nmain 1' ]]; then
    cat "$work_root/initializer-app-run.log" >&2
    echo "Unexpected module initializer output: $initializer_output" >&2
    exit 1
  fi
fi

corrupt_package_root="$consumer_root/corrupt-host-package"
cp -R "$host_package_root" "$corrupt_package_root"
wasm_opt_name=wasm-opt
if [[ "$host_rid" == win-* ]]; then
  wasm_opt_name=wasm-opt.exe
fi
printf '%s\n' 'invalid tool payload' > "$corrupt_package_root/tools/bin/$wasm_opt_name"
dotnet_corrupt_package_root="$corrupt_package_root"
if command -v cygpath >/dev/null 2>&1; then
  dotnet_corrupt_package_root="$(cygpath -w "$corrupt_package_root")"
fi
expect_failure_contains "$work_root/corrupt-host-package.log" 'NWSDK040' \
  dotnet msbuild "$app_project" -target:NetWasmSdkResolveBuildEnvironment \
    -p:NetWasmHostToolsPackageRoot="$dotnet_corrupt_package_root" -nologo

if [[ "$host_rid" == linux-* ]]; then
  bundled_library="$host_package_root/tools/bin/libatomic.so.1"
  [[ -f "$bundled_library" ]] || {
    echo "Linux Node's bundled libatomic.so.1 is missing" >&2
    exit 1
  }
  library_probe_root="$consumer_root/libatomic-probe"
  cp -R "$host_package_root" "$library_probe_root"
  rm "$library_probe_root/tools/bin/libatomic.so.1"
  expect_failure_contains "$work_root/missing-libatomic.log" 'NWSDK040' \
    dotnet msbuild "$app_project" -target:NetWasmSdkResolveBuildEnvironment \
      -p:NetWasmHostToolsPackageRoot="$library_probe_root" -nologo
  printf '%s\n' 'invalid libatomic payload' > "$library_probe_root/tools/bin/libatomic.so.1"
  expect_failure_contains "$work_root/corrupt-libatomic.log" 'NWSDK040' \
    dotnet msbuild "$app_project" -target:NetWasmSdkResolveBuildEnvironment \
      -p:NetWasmHostToolsPackageRoot="$library_probe_root" -nologo
fi

printf 'SDK consumer qualification PASS: %s %s\n' "$(uname -s)" "$(uname -m)"

#!/usr/bin/env bash
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
layout=""
output=""
target="wasm32"
configuration="release"
native_profile="size"
force_component_collection=0
gc_stress=0
output_kind="module"
collector_output=""
wasi_output=""
nowasi_output=""
plain_core_module=0
collector="compact"
link_map=""
additional_sources=()
source "$repo_root/eng/side-by-side.sh"
# How many C files a relocatable runtime compiles at once.
side_by_side_limit="${NETWASM_COMPILE_JOBS:-1}"
[[ "$side_by_side_limit" =~ ^[1-9][0-9]*$ ]] || {
    echo "NETWASM_COMPILE_JOBS must be a positive whole number" >&2
    exit 2
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --runtime-layout) layout="$2"; shift 2 ;;
        --output) output="$2"; shift 2 ;;
        --target) target="$2"; shift 2 ;;
        --configuration) configuration="$2"; shift 2 ;;
        --native-profile) native_profile="$2"; shift 2 ;;
        --force-component-collection) force_component_collection=1; shift ;;
        --gc-stress) gc_stress=1; shift ;;
        --relocatable) output_kind="relocatable"; shift ;;
        --collector-output) collector_output="$2"; shift 2 ;;
        --wasi-output) wasi_output="$2"; shift 2 ;;
        --nowasi-output) nowasi_output="$2"; shift 2 ;;
        --plain-core-module) plain_core_module=1; shift ;;
        --collector) collector="$2"; shift 2 ;;
        --link-map) link_map="$2"; shift 2 ;;
        --additional-source) additional_sources+=("$2"); shift 2 ;;
        *) echo "unknown runtime-build option '$1'" >&2; exit 2 ;;
    esac
done

[[ "$collector" = compact || "$collector" = netwasm || "$collector" = netwasmgen || "$collector" = bump ]] || {
    echo "collector must be 'compact', 'netwasm', 'netwasmgen' or 'bump'" >&2
    exit 2
}

[[ -z "$link_map" || "$output_kind" = module ]] || {
    echo "--link-map requires a final runtime module" >&2
    exit 2
}
[[ -z "$collector_output" || "$output_kind" = relocatable ]] || {
    echo "--collector-output requires a relocatable runtime archive" >&2
    exit 2
}
[[ ( -z "$wasi_output" && -z "$nowasi_output" ) || "$output_kind" = relocatable ]] || {
    echo "--wasi-output and --nowasi-output require a relocatable runtime archive" >&2
    exit 2
}
[[ "$plain_core_module" = 0 || "$output_kind" = module ]] || {
    echo "--plain-core-module requires a final runtime module; an archive has both with --nowasi-output" >&2
    exit 2
}
[[ -f "$layout" ]] || { echo "missing --runtime-layout file '$layout'" >&2; exit 2; }
[[ -n "$output" ]] || { echo "missing required option '--output'" >&2; exit 2; }
[[ "$target" = wasm32 || "$target" = wasm64 ]] || {
    echo "target must be 'wasm32' or 'wasm64'" >&2
    exit 2
}
[[ "$configuration" = debug || "$configuration" = release ]] || {
    echo "configuration must be 'debug' or 'release'" >&2
    exit 2
}
[[ "$native_profile" = size || "$native_profile" = speed ]] || {
    echo "native profile must be 'size' or 'speed'" >&2
    exit 2
}
[[ "$configuration" != debug || "$native_profile" = size ]] || {
    echo "the speed native profile requires release configuration" >&2
    exit 2
}
native_optimization=-Oz
if [[ "$native_profile" = speed ]]; then
    native_optimization=-O3
fi

for source in "${additional_sources[@]}"; do
    [[ -f "$source" ]] || { echo "missing additional runtime source" >&2; exit 2; }
done
[[ ${#additional_sources[@]} = 0 || "$output_kind" = module ]] || {
    echo "additional sources require a final runtime module" >&2
    exit 2
}
[[ "$output_kind" != relocatable || ( -n "$wasi_output" && -n "$nowasi_output" ) ]] || {
    echo "--relocatable requires --wasi-output and --nowasi-output" >&2
    exit 2
}
[[ "$output_kind" != relocatable || -n "$collector_output" ]] || {
    echo "--relocatable requires --collector-output" >&2
    exit 2
}

# Node's require() resolves a bare relative path as a package name. Canonicalize
# the user-provided layout before the manifest reads below so the documented
# relative-path invocation is valid as well as absolute fixture paths.
layout="$(cd "$(dirname "$layout")" && pwd)/$(basename "$layout")"

command -v node >/dev/null || { echo "missing required tool: node" >&2; exit 1; }
runtime_policy="$repo_root/src/NetWasm.Runtime.Pack/runtime/runtime-policy.json"
[[ -f "$runtime_policy" ]] || {
    echo "missing runtime-pack policy '$runtime_policy'" >&2
    exit 1
}
runtime_layout_values="$(node - "$layout" "$runtime_policy" "$target" <<'NODE'
const fs = require("node:fs");

const [layoutPath, policyPath, requestedTarget] = process.argv.slice(2);
let layout;
let policy;
try {
  layout = JSON.parse(fs.readFileSync(layoutPath, "utf8"));
  policy = JSON.parse(fs.readFileSync(policyPath, "utf8"));
} catch {
  process.stderr.write("runtime layout contract evidence is malformed\n");
  process.exit(1);
}
if (!layout || typeof layout !== "object" || Array.isArray(layout) ||
    ![3, 4].includes(layout.schemaVersion) ||
    !Array.isArray(layout.nativeImports) ||
    layout.target !== requestedTarget ||
    !Number.isSafeInteger(layout.applicationStaticDataEnd) ||
    Object.prototype.hasOwnProperty.call(layout, "runtimeGlobalBase")) {
  process.stderr.write(
    "runtime layout must contain schemaVersion 3 or 4, matching target, nativeImports and applicationStaticDataEnd\n");
  process.exit(1);
}

if (!Array.isArray(layout.runtimeFeatures) ||
    layout.runtimeFeatures.some(feature => typeof feature !== "string") ||
    new Set(layout.runtimeFeatures).size !== layout.runtimeFeatures.length ||
    [...layout.runtimeFeatures].sort().some((feature, index) =>
      feature !== layout.runtimeFeatures[index])) {
  process.stderr.write("runtime layout features must be a canonical string array\n");
  process.exit(1);
}

if (!policy?.targets?.[requestedTarget] || !Number.isSafeInteger(policy.alignment) ||
    policy.alignment <= 0) {
  process.stderr.write("runtime-pack policy has no valid target alignment\n");
  process.exit(1);
}

// The native stack is below the application's data, as in the runtime pack's link.
if (!(layout.applicationStaticDataEnd >= policy.nativeStackSizeBytes)) {
  process.stderr.write("runtime layout applicationStaticDataEnd is within the native stack\n");
  process.exit(1);
}
const runtimeGlobalBase = Math.ceil(
  layout.applicationStaticDataEnd / policy.alignment) * policy.alignment;
if (!Number.isSafeInteger(runtimeGlobalBase)) {
  process.stderr.write("runtime layout base exceeds the supported integer range\n");
  process.exit(1);
}
// The compiler records the optional runtime features the program uses: ephemeron
// code only when ConditionalWeakTable is reachable, and so on.
const includeEphemerons = layout.runtimeFeatures.includes("ephemeron-handles");
const includeStructuredCommandDiagnostics = layout.runtimeFeatures.includes("structured-command-diagnostics");
const includeFinalization = layout.runtimeFeatures.includes("finalization");
const includeArraySetValue = layout.runtimeFeatures.includes("array-set-value");
// The hash seed's wasi:random import stays out of a program that never seeds a hash.
const includeRandomSeed = layout.runtimeFeatures.includes("random-seed");
const includeObjectClone = layout.runtimeFeatures.includes("object-clone");
const includeUninitializedArrays = layout.runtimeFeatures.includes("uninitialized-arrays");
// The shared arrays' casts, copies and stores stay out of a program that creates no shared array.
const includeSharedArrays = layout.runtimeFeatures.includes("shared-arrays");
// The C library functions the program imports (CoreLib's Math and MathF call libm): the runtime links the C
// library and exports them, as RuntimeSystemImportPartitioner does for a runtime pack.
const systemExports = [...new Set(layout.nativeImports
  .filter(nativeImport => nativeImport?.libraryName === "libc")
  .map(nativeImport => nativeImport.entryPoint))].sort();
if (systemExports.some(name => typeof name !== "string" || !/^[A-Za-z_][A-Za-z0-9_]*$/.test(name))) {
  process.stderr.write("runtime layout C library imports must name C functions\n");
  process.exit(1);
}
// A program with native callbacks brings the object file that holds them, beside its layout, and the functions the
// application imports from it.
const callbackSupport = layout.schemaVersion === 4 ? layout.nativeCallbackSupport : undefined;
if (layout.schemaVersion === 4 &&
    (typeof callbackSupport?.fileName !== "string" || !/^[A-Za-z0-9_.-]+\.o$/.test(callbackSupport.fileName) ||
     !Array.isArray(callbackSupport.temporaryRuntimeExports) ||
     callbackSupport.temporaryRuntimeExports.some(name => typeof name !== "string" || !/^[A-Za-z_][A-Za-z0-9_]*$/.test(name)))) {
  process.stderr.write("runtime layout schemaVersion 4 must name its callback object and the runtime exports it needs\n");
  process.exit(1);
}
const programExports = [...systemExports, ...(callbackSupport?.temporaryRuntimeExports ?? [])];
process.stdout.write(
  `${layout.target}\n${runtimeGlobalBase}\n${includeEphemerons ? 1 : 0}\n${includeStructuredCommandDiagnostics ? 1 : 0}\n${includeFinalization ? 1 : 0}\n${includeArraySetValue ? 1 : 0}\n${includeRandomSeed ? 1 : 0}\n${includeObjectClone ? 1 : 0}\n${includeUninitializedArrays ? 1 : 0}\n${includeSharedArrays ? 1 : 0}\ncallbacks=${callbackSupport?.fileName ?? ""}\nexports=${programExports.join(" ")}`);
NODE
)"
runtime_target="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
runtime_global_base="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_ephemerons="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_structured_command_diagnostics="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_finalization="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_array_set_value="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_random_seed="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_object_clone="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_uninitialized_arrays="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
include_shared_arrays="${runtime_layout_values%%$'\n'*}"
runtime_layout_values="${runtime_layout_values#*$'\n'}"
callback_object_line="${runtime_layout_values%%$'\n'*}"
callback_object="${callback_object_line#callbacks=}"
# The export line is marked, so an empty list survives the command substitution's trailing-newline trim.
program_exports_line="${runtime_layout_values#*$'\n'}"
[[ "$callback_object_line" = callbacks=* && "$program_exports_line" = exports=* ]] || {
    echo "runtime layout contract validation failed" >&2
    exit 1
}
read -r -a program_exports <<< "${program_exports_line#exports=}"
if [[ -n "$callback_object" ]]; then
    callback_object="$(dirname "$layout")/$callback_object"
    [[ -f "$callback_object" ]] || { echo "missing native callback object '$callback_object'" >&2; exit 2; }
fi
[[ "$runtime_target" = "$target" && "$runtime_global_base" =~ ^[0-9]+$ &&
   "$include_ephemerons" =~ ^[01]$ &&
   "$include_structured_command_diagnostics" =~ ^[01]$ &&
   "$include_finalization" =~ ^[01]$ &&
   "$include_array_set_value" =~ ^[01]$ &&
   "$include_random_seed" =~ ^[01]$ &&
   "$include_object_clone" =~ ^[01]$ &&
   "$include_uninitialized_arrays" =~ ^[01]$ &&
   "$include_shared_arrays" =~ ^[01]$ ]] || {
    echo "runtime layout contract validation failed" >&2
    exit 1
}

for tool in wasm-tools; do
    command -v "$tool" >/dev/null || { echo "missing required tool: $tool" >&2; exit 1; }
done

toolchain="$repo_root/eng/toolchain.json"
emscripten_version="$(node -p 'require(process.argv[1]).emscripten' "$toolchain")"
emsdk_root="${NETWASM_EMSDK_ROOT:-${EMSDK_ROOT:-}}"
if [[ -n "$emsdk_root" ]]; then
    [[ -f "$emsdk_root/emsdk_env.sh" ]] || {
        echo "missing Emscripten SDK environment '$emsdk_root/emsdk_env.sh'" >&2
        exit 1
    }
    export EMSDK_QUIET=1
    source "$emsdk_root/emsdk_env.sh"
fi
command -v emcc >/dev/null || {
    echo "missing Emscripten; set NETWASM_EMSDK_ROOT to an emsdk installation" >&2
    exit 1
}
command -v emar >/dev/null || {
    echo "missing Emscripten archiver; set NETWASM_EMSDK_ROOT to an emsdk installation" >&2
    exit 1
}
actual_emscripten="$(emcc --version | sed -nE \
    '1s/.*\) ([0-9]+(\.[0-9]+)+)([-+][^ ]+)? .*/\1/p')"
[[ "$actual_emscripten" = "$emscripten_version" ]] || {
    echo "Emscripten $emscripten_version is required; found $actual_emscripten" >&2
    exit 1
}

defines=()
collector_defines=()
if [[ "$collector" = compact || "$collector" = netwasm || "$collector" = netwasmgen ]]; then
    # Internal collector invariants stay checked in debug builds. Shipping
    # assertion messages also retains libc's diagnostic formatting machinery.
    # Public argument, overflow and allocation checks are ordinary code.
    if [[ "$configuration" = release ]]; then
        collector_defines+=(-DNDEBUG)
    fi
fi
if [[ "$gc_stress" = 1 ]]; then
    # Collects before every managed allocation, for qualification: a missing
    # root then frees what it should keep at the first chance. Bump never
    # collects.
    [[ "$collector" = compact || "$collector" = netwasm || "$collector" = netwasmgen ]] || {
        echo "--gc-stress requires the compact, netwasm or netwasmgen collector" >&2
        exit 2
    }
    collector_defines+=(-DNETWASM_GC_STRESS)
fi
if [[ "$collector" = compact ]]; then
    # Compact shares NetWasmGC's adapters and lifetime layer around its own core.
    collector_defines+=(-DNETWASM_GC_COMPACT)
fi
if [[ "$collector" = netwasmgen ]]; then
    # The runtime's own stores of references record themselves for a collector with generations.
    collector_defines+=(-DNETWASM_GC_GENERATIONAL)
fi
if [[ "$force_component_collection" = 1 ]]; then
    defines+=(-DNETWASM_FORCE_COMPONENT_COLLECTION)
fi
gc_work="$repo_root/src/NetWasm.Runtime/collector/netwasm"
if [[ "$collector" = bump ]]; then
    gc_work="$repo_root/src/NetWasm.Runtime/collector/bump"
fi
if [[ "$include_finalization" = 0 ]]; then
    defines+=(-DNETWASM_NO_FINALIZATION)
fi
if [[ "$include_array_set_value" = 0 ]]; then
    defines+=(-DNETWASM_NO_ARRAY_SET_VALUE)
fi
if [[ "$include_random_seed" = 0 ]]; then
    defines+=(-DNETWASM_NO_RANDOM_SEED)
fi
if [[ "$include_object_clone" = 0 ]]; then
    defines+=(-DNETWASM_NO_OBJECT_CLONE)
fi
if [[ "$include_shared_arrays" = 0 ]]; then
    defines+=(-DNETWASM_NO_SHARED_ARRAYS)
fi
if [[ "$include_uninitialized_arrays" = 0 ]]; then
    defines+=(-DNETWASM_NO_UNINITIALIZED_ARRAYS)
fi

optimization=("$native_optimization" -flto)
configuration_defines=()
if [[ "$configuration" = debug ]]; then
    optimization=(-O0)
    configuration_defines=(-DNETWASM_GC_DIAGNOSTICS)
fi
if [[ "$include_structured_command_diagnostics" = 1 ]]; then
    configuration_defines+=("-DNETWASM_STRUCTURED_COMMAND_DIAGNOSTICS")
fi
# NetWasm does not currently publish DWARF. Keep this explicit because recent
# Emscripten builds can otherwise retain native-runtime DWARF in -O0 output.
debug_information=(-g0)
mkdir -p "$(dirname "$output")"
runtime_work="$(mktemp -d "${TMPDIR:-/tmp}/netwasm-runtime.XXXXXX")"
trap 'rm -rf "$runtime_work"' EXIT
# Wasm SIMD, which every NetWasm program already requires, so clang can vectorize the runtime's C.
target_args=(-msimd128)
if [[ "$target" = wasm64 ]]; then
    target_args+=(-sMEMORY64=1)
fi

# Keep native interface metadata in an ordinary relocatable object. Both final
# module linking and runtime-pack archive linking retain this custom section;
# component creation combines it with the application's independent WIT world.
objcopy="$EMSDK/upstream/bin/llvm-objcopy"
[[ -x "$objcopy" ]] || { echo "missing Emscripten object copier" >&2; exit 1; }
wasm-tools component embed "$repo_root/src/NetWasm.Runtime/wit" \
    --only-custom --encoding utf8 --output "$runtime_work/component-type.bin"
emcc -x c -c /dev/null "${target_args[@]}" -o "$runtime_work/metadata-empty.o"
metadata_object="$runtime_work/runtime-component-type.o"
"$objcopy" --add-section \
    "component-type:netwasm-runtime=$runtime_work/component-type.bin" \
    "$runtime_work/metadata-empty.o" "$metadata_object"
node "$repo_root/src/NetWasm.Runtime.Pack/tools/validate-runtime-component-metadata.mjs" \
    "$metadata_object" "$runtime_work/component-type.bin"

runtime_sources=(
  "$repo_root/src/NetWasm.Runtime/native_runtime.c"
  "$repo_root/src/NetWasm.Runtime/runtime_system_initializer.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_finalizer_safepoint.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_libc_initializer.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_instance_starter.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_startup_snapshot.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_posix_io.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_stdio.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_posix_exit.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_posix_unavailable.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_abort.c" \
  "$repo_root/src/NetWasm.Runtime/runtime_posix_host.c" \
  "$repo_root/src/NetWasm.Runtime/object_data_address_resolver.c" \
  "$repo_root/src/NetWasm.Runtime/gc_metric_reader.c" \
  "$repo_root/src/NetWasm.Runtime/collector/weak_handle_table.c" \
  "$repo_root/src/NetWasm.Runtime/collector/strong_handle_table.c" \
  "$repo_root/src/NetWasm.Runtime/collector/gc_handle_table.c" \
  "$repo_root/src/NetWasm.Runtime/collector/identity_hash.c" \
  "$repo_root/src/NetWasm.Runtime/collector/reference_store.c" \
  "$repo_root/src/NetWasm.Runtime/collector/pinning.c"
)
if [[ "$include_ephemerons" = 1 ]]; then
    runtime_sources+=(
      "$repo_root/src/NetWasm.Runtime/ephemeron_runtime.c"
      "$repo_root/src/NetWasm.Runtime/collector/ephemeron_handle_table.c"
    )
fi
if [[ "$collector" = bump ]]; then
    defines+=(-DNETWASM_BUMP_COLLECTOR)
    runtime_sources+=("$repo_root/src/NetWasm.Runtime/collector/bump_runtime.c")
    collector_sources=("$gc_work/bump_arena.c")
else
    for adapter in weak_reference metadata roots allocation lifecycle collection finalization; do
        runtime_sources+=("$gc_work/$adapter.c")
    done
    if [[ "$include_ephemerons" = 1 ]]; then
        runtime_sources+=("$gc_work/ephemeron.c")
    fi
    # Compact has its own size-first core behind NetWasmGC's interface.
    collector_core="$gc_work/netwasm_gc.c"
    if [[ "$collector" = compact ]]; then collector_core="$gc_work/compact_gc.c"; fi
    collector_sources=("$collector_core" "$gc_work/lifetime.c" "$gc_work/address_index.c")
    if [[ "$collector" = netwasmgen ]]; then
        # NetWasmGC with generations is its own core, which includes NetWasmGC's, and what reports a store
        # that qualification finds without its write barrier.
        collector_sources=("$gc_work/generational_gc.c" "$gc_work/lifetime.c" "$gc_work/address_index.c"
            "$gc_work/missed_reference_write.c")
    fi
    # What the program compiled with checked memory accesses calls before each one.
    if [[ "$gc_stress" = 1 ]]; then collector_sources+=("$gc_work/checked_access.c"); fi
fi
# The runtime's WASI uses. A runtime pack keeps them in their own archive, with
# runtime_platform_nowasi.c's replacements for a plain core module in another.
platform_sources=(
  "$repo_root/src/NetWasm.Runtime/runtime_environment_reader.c"
  "$repo_root/src/NetWasm.Runtime/runtime_standard_output.c"
  "$repo_root/src/NetWasm.Runtime/runtime_process_exit.c"
  "$repo_root/src/NetWasm.Runtime/runtime_random_seed.c"
  "$repo_root/src/NetWasm.Runtime/runtime_clock_reader.c"
)
if [[ "$plain_core_module" = 1 ]]; then
    runtime_sources+=("$repo_root/src/NetWasm.Runtime/runtime_platform_nowasi.c")
elif [[ "$output_kind" = module ]]; then
    runtime_sources+=("${platform_sources[@]}")
fi
if [[ "$output_kind" = module ]]; then
    # A pack keeps the environment in the archive a program links lazily (regenerate-runtime-pack.sh).
    runtime_sources+=("$repo_root/src/NetWasm.Runtime/runtime_environment_publisher.c")
fi
runtime_sources+=("${additional_sources[@]}")
libc_internal_include="$EMSDK/upstream/emscripten/system/lib/libc/musl/src/internal"
libc_arch_include="$EMSDK/upstream/emscripten/system/lib/libc/musl/arch/emscripten"
libc_source_include="$EMSDK/upstream/emscripten/system/lib/libc"
if [[ "$output_kind" = relocatable ]]; then
    archive_work="$runtime_work/archive"
    mkdir "$archive_work"
    # The runtime's sources compile from the repository's root, by their path in it.
    compile_repository_source() {
        local source="$1" object="$2"
        shift 2
        cd "$repo_root"
        emcc "${source#"$repo_root"/}" -c "$@" -o "$object"
    }
    runtime_objects=("$metadata_object")
    for source in "${runtime_sources[@]}"; do
        object="$archive_work/runtime-$(basename "${source%.c}").o"
        [[ "$source" = "$repo_root"/* ]] || {
            echo "relocatable runtime sources must belong to the repository" >&2
            exit 2
        }
        start_side_by_side compile_repository_source "$source" "$object" \
            -I"$repo_root/src/NetWasm.Runtime" -I"$gc_work" \
            -I"$libc_internal_include" -I"$libc_arch_include" -I"$libc_source_include" \
            "${defines[@]}" "${configuration_defines[@]}" "${collector_defines[@]}" \
            -DNETWASM_RUNTIME_PACK \
            "${target_args[@]}" "${optimization[@]}" \
            "${debug_information[@]}"
        runtime_objects+=("$object")
    done
    # The speed profile carries musl's math routines CoreLib reaches, compiled for speed from the pinned Emscripten's own
    # musl (src/NetWasm.Runtime/speed-libm-sources.txt says why): plain objects, as Emscripten keeps its libcall math out
    # of LTO, with musl's flags and -fno-builtin, ahead of libc.a's -Os build in every O1 to O3 link.
    if [[ "$native_profile" = speed ]]; then
        musl_root="$EMSDK/upstream/emscripten/system/lib/libc/musl"
        # Emscripten's own float.h defines FLT_ROUNDS twice, which none of these sources reads; every one would warn.
        musl_flags=(-std=c99 -D_XOPEN_SOURCE=700 -fno-builtin -Wno-unused-result -Wno-bitwise-op-parentheses
            -Wno-shift-op-parentheses -Wno-constant-conversion -Wno-macro-redefined
            -I"$musl_root/arch/emscripten" -I"$musl_root/arch/generic" -I"$musl_root/src/internal"
            -I"$musl_root/src/include" -I"$musl_root/include" -I"$libc_source_include"
            -I"$EMSDK/upstream/emscripten/system/lib/pthread")
        while IFS= read -r math_source; do
            [[ -z "$math_source" || "$math_source" == \#* ]] && continue
            [[ -f "$musl_root/src/math/$math_source" ]] || {
                echo "missing musl math source '$math_source' in the pinned Emscripten" >&2
                exit 1
            }
            object="$archive_work/libm-${math_source%.c}.o"
            start_side_by_side emcc "$musl_root/src/math/$math_source" -c "${musl_flags[@]}" "${target_args[@]}" -O3 \
                "${debug_information[@]}" -o "$object"
            runtime_objects+=("$object")
        done < "$repo_root/src/NetWasm.Runtime/speed-libm-sources.txt"
    fi
    finish_side_by_side
    # emar never removes members, so a rebuilt archive starts empty.
    rm -f "$output"
    emar rcs "$output" "${runtime_objects[@]}"
    mkdir -p "$(dirname "$collector_output")"
    collector_objects=()
    for source in "${collector_sources[@]}"; do
        object="$archive_work/collector-$(basename "${source%.c}").o"
        start_side_by_side emcc "$source" -c "${target_args[@]}" "${optimization[@]}" "${collector_defines[@]}" \
            "${debug_information[@]}" -o "$object"
        collector_objects+=("$object")
    done
    finish_side_by_side
    rm -f "$collector_output"
    emar rcs "$collector_output" "${collector_objects[@]}"
    compile_platform() {
        local archive="$1"
        shift
        local objects=()
        for source in "$@"; do
            local object="$archive_work/platform-$(basename "${source%.c}").o"
            start_side_by_side compile_repository_source "$source" "$object" \
                -I"$repo_root/src/NetWasm.Runtime" \
                -I"$libc_internal_include" -I"$libc_arch_include" -I"$libc_source_include" \
                "${defines[@]}" "${configuration_defines[@]}" -DNETWASM_RUNTIME_PACK \
                "${target_args[@]}" "${optimization[@]}" "${debug_information[@]}"
            objects+=("$object")
        done
        finish_side_by_side
        mkdir -p "$(dirname "$archive")"
        rm -f "$archive"
        emar rcs "$archive" "${objects[@]}"
    }
    compile_platform "$wasi_output" "${platform_sources[@]}"
    compile_platform "$nowasi_output" "$repo_root/src/NetWasm.Runtime/runtime_platform_nowasi.c"
else
    initial_memory="$(( (runtime_global_base + 4194304 + 65535) / 65536 * 65536 ))"
    emcc_args=(
      "$metadata_object"
      "${runtime_sources[@]}"
      "${collector_sources[@]}"
      -I"$repo_root/src/NetWasm.Runtime" -I"$gc_work" -I"$libc_internal_include" -I"$libc_arch_include"
      -I"$libc_source_include" "${defines[@]}" "${configuration_defines[@]}" "${collector_defines[@]}"
    )
    if [[ "$target" = wasm64 ]]; then
        emcc_args+=(-sMEMORY64=1 -sWASM_BIGINT=1)
    fi
    emcc_args+=(-sSTANDALONE_WASM=1 -sFILESYSTEM=0 -sMALLOC=emmalloc)
    # The product's memory limit for the target: emcc's default maximum stops at 2 GiB.
    maximum_memory="$(node -p "require(process.argv[1]).targets[process.argv[2]].defaultMaximumMemorySizeBytes" \
        "$repo_root/src/NetWasm.Runtime.Pack/runtime/runtime-policy.json" "$target")"
    emcc_args+=(-sMAXIMUM_MEMORY="$maximum_memory")
    if [[ -n "$link_map" ]]; then
        mkdir -p "$(dirname "$link_map")"
        emcc_args+=(--emit-symbol-map -Wl,--print-gc-sections "-Wl,-Map=$link_map")
    fi
    for name in ${program_exports[@]+"${program_exports[@]}"}; do
        emcc_args+=("-Wl,--export=$name")
    done
    if [[ -n "$callback_object" ]]; then
        # The module as the linker writes it: the caller redirects native code's indirect calls in it, which the linker
        # alone pads for that, by the function table it exports.
        emcc_args+=("$callback_object" --oformat=bare -Wl,--export-table)
    fi
    emcc_args+=(
        -Wl,--stack-first "-Wl,--global-base=$runtime_global_base" -sINITIAL_MEMORY="$initial_memory"
        -sALLOW_MEMORY_GROWTH=1 -Wl,--no-entry -Wl,--gc-sections
        "${optimization[@]}" "${debug_information[@]}" -o "$output"
    )
    emcc "${emcc_args[@]}"
    wasm-tools validate "$output" --features all
    node "$repo_root/src/NetWasm.Runtime.Pack/tools/validate-runtime-component-metadata.mjs" \
        "$output" "$runtime_work/component-type.bin"
fi

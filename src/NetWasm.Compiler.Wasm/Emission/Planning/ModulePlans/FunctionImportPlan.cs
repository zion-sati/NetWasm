// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// The functions the module imports after the runtime's and the interop helpers': the JSImports, the WIT imports, the native
// symbols, the callbacks' address getters and the unmanaged call sites' trampolines, in that order. EndIndex is the index
// after the last one.
internal sealed record FunctionImportPlan(
    NativeImportPlan NativeImports,
    NativeCallbackPlan NativeCallbacks,
    ImmutableDictionary<EntityKey, WasmFunctionIndex> Methods,
    int EndIndex);

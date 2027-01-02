// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal sealed class FunctionTablePlanner : IFunctionTablePlanner
{
    public WasmModuleTable? Plan(
        NativeCallbackPlan callbacks, ImmutableArray<NativeCallTrampoline> trampolines, IReadOnlyDictionary<string, int> entryPoints)
    {
        ArgumentNullException.ThrowIfNull(callbacks);
        ArgumentNullException.ThrowIfNull(entryPoints);
        if (callbacks.AddressedMethods.IsEmpty && trampolines.IsEmpty) return null;
        return new(
            // A trampoline takes the callee's arguments, then the pointer.
            [.. trampolines.Select(static trampoline => trampoline.Type with { Parameters = trampoline.Type.Parameters[..^1] })],
            [.. callbacks.AddressedMethods.Select(callback => entryPoints[callback.ThunkExportName])]);
    }
}

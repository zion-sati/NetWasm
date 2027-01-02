// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal interface IFunctionTablePlanner
{
    // The table of the methods whose address the program takes, given each entry point's function by its name; null for a
    // program that takes no address and calls through no pointer.
    WasmModuleTable? Plan(
        NativeCallbackPlan callbacks, ImmutableArray<NativeCallTrampoline> trampolines, IReadOnlyDictionary<string, int> entryPoints);
}

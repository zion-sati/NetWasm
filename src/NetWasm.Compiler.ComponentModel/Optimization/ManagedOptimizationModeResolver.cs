// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.Optimization;

// The compiler does the same work at every level of a mode, so testing one level of each tests what all of them ship;
// within a mode the levels differ in what wasm-opt runs.
public sealed class ManagedOptimizationModeResolver : IManagedOptimizationModeResolver
{
    public ManagedOptimizationMode Resolve(FinalWasmOptimization level) => level switch
    {
        FinalWasmOptimization.None or FinalWasmOptimization.O0 => ManagedOptimizationMode.Development,
        FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3 => ManagedOptimizationMode.Speed,
        FinalWasmOptimization.Os or FinalWasmOptimization.Oz => ManagedOptimizationMode.Size,
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };
}

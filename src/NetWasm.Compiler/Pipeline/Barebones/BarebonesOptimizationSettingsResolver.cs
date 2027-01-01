// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A barebones program's library makes no comparer object, so every call of a default comparer is direct. Its module may be a few hundred
// bytes, and a loop with vectors adds 150 or more, so the presets for size write one only where the program's build asks for it.
internal sealed class BarebonesOptimizationSettingsResolver(IWasmOptimizationSettingsResolver settings) : IWasmOptimizationSettingsResolver
{
    private readonly IWasmOptimizationSettingsResolver _settings = settings ?? throw new ArgumentNullException(nameof(settings));

    public WasmOptimizationSettings Resolve(FinalWasmOptimization preset, WasmOptimizationOverrides? options = null)
    {
        var resolved = _settings.Resolve(preset, options) with { DefaultComparerCalls = DefaultComparerCallPolicy.AlwaysDirect };
        if (preset is not (FinalWasmOptimization.Os or FinalWasmOptimization.Oz)) return resolved;
        return resolved with
        {
            LoopVectorization = options?.LoopVectorization == ManagedLoopVectorization.Enabled
                ? resolved.LoopVectorization : LoopVectorizationPolicy.Disabled,
            ConditionalLoopVectorization = options?.ConditionalLoopVectorization == ManagedConditionalLoopVectorization.Enabled
                ? resolved.ConditionalLoopVectorization : ConditionalLoopVectorizationPolicy.Disabled,
        };
    }
}

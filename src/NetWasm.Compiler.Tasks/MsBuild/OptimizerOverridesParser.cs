// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Tasks.MsBuild;

// The wasm-opt settings the link tasks take beside the managed ones: convergence and merging similar functions are
// opt-in, and an empty NetWasmOptimizerLowMemoryUnused leaves the fold off.
internal static class OptimizerOverridesParser
{
    public static WasmOptimizationOverrides? Apply(
        WasmOptimizationOverrides? overrides,
        bool converge,
        string lowMemoryUnused,
        bool mergeSimilarFunctions = false,
        bool relaxedSimd = false)
    {
        if (converge)
            overrides = (overrides ?? new()) with { Converge = true };
        if (mergeSimilarFunctions)
            overrides = (overrides ?? new()) with { MergeSimilarFunctions = true };
        if (relaxedSimd)
            overrides = (overrides ?? new()) with { RelaxedSimd = true };
        return ParseLowMemoryUnused(lowMemoryUnused) is { } value
            ? (overrides ?? new()) with { LowMemoryUnused = value }
            : overrides;
    }

    private static bool? ParseLowMemoryUnused(string value) => value.ToLowerInvariant() switch
    {
        "" => null,
        "true" => true,
        "false" => false,
        _ => throw new InvalidTaskInputException(
            "NetWasmOptimizerLowMemoryUnused must be true, false or empty."),
    };
}

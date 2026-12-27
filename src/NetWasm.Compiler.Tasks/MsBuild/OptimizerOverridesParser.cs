// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Tasks.MsBuild;

// The final module's settings the link tasks take beside the managed ones: convergence is opt-in, and an empty
// NetWasmOptimizerLowMemoryUnused or NetWasmOptimizerMergeSimilarFunctions keeps the preset's choice.
internal static class OptimizerOverridesParser
{
    public static WasmOptimizationOverrides? Apply(
        WasmOptimizationOverrides? overrides,
        bool converge,
        string lowMemoryUnused,
        string mergeSimilarFunctions = "",
        bool relaxedSimd = false)
    {
        if (converge)
            overrides = (overrides ?? new()) with { Converge = true };
        if (ParseChoice(mergeSimilarFunctions, "NetWasmOptimizerMergeSimilarFunctions") is { } merge)
            overrides = (overrides ?? new()) with { MergeSimilarFunctions = merge };
        if (relaxedSimd)
            overrides = (overrides ?? new()) with { RelaxedSimd = true };
        return ParseChoice(lowMemoryUnused, "NetWasmOptimizerLowMemoryUnused") is { } value
            ? (overrides ?? new()) with { LowMemoryUnused = value }
            : overrides;
    }

    private static bool? ParseChoice(string value, string property) => value.ToLowerInvariant() switch
    {
        "" => null,
        "true" => true,
        "false" => false,
        _ => throw new InvalidTaskInputException($"{property} must be true, false or empty."),
    };
}

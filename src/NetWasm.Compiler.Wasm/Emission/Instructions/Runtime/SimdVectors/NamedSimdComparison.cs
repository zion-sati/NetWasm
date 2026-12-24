// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// The comparison of a LessThanAll, GreaterThanOrEqualAny or similar method, read from its name; any other name is a
// defect of whoever classified the method.
internal sealed class NamedSimdComparison : ISimdComparisonSelector
{
    private static readonly FrozenDictionary<string, SimdComparison> Comparisons = new Dictionary<string, SimdComparison>
    {
        ["LessThanAll"] = SimdComparison.LessThan,
        ["LessThanAny"] = SimdComparison.LessThan,
        ["LessThanOrEqualAll"] = SimdComparison.LessOrEqual,
        ["LessThanOrEqualAny"] = SimdComparison.LessOrEqual,
        ["GreaterThanAll"] = SimdComparison.GreaterThan,
        ["GreaterThanAny"] = SimdComparison.GreaterThan,
        ["GreaterThanOrEqualAll"] = SimdComparison.GreaterOrEqual,
        ["GreaterThanOrEqualAny"] = SimdComparison.GreaterOrEqual,
    }.ToFrozenDictionary();

    public SimdComparison Select(RuntimeIntrinsicEmissionRequest request) =>
        Comparisons.TryGetValue(request.Method.Definition.Name, out var comparison)
            ? comparison
            : throw new System.InvalidOperationException(
                $"'{request.Method.Definition.Name}' is not a vector comparison that tests every lane or any lane");
}

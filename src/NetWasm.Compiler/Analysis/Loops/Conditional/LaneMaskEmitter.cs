// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class LaneMaskEmitter(IVectorLoopMethodResolver methods, ILaneComparisonMethodSelector comparisons) : ILaneMaskEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILaneComparisonMethodSelector _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public void Emit(ElementwiseVectorCode code, LaneComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(comparison);
        var method = _comparisons.Select(comparison.Relation, comparison.Unordered);
        code.Value(comparison.Left);
        code.Value(comparison.Right);
        code.Call(_methods.Resolve(VectorLoopMethod.Binary(method.Name), code.Lane));
        if (method.Complemented) code.Call(_methods.Resolve(new VectorLoopOperator("op_OnesComplement"), code.Lane));
    }
}

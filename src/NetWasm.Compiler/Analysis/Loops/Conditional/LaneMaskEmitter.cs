// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class LaneMaskEmitter(IVectorLoopMethodResolver methods, ILaneComparisonMethodSelector methodNames) : ILaneMaskEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILaneComparisonMethodSelector _methodNames = methodNames ?? throw new ArgumentNullException(nameof(methodNames));

    public void Emit(ElementwiseVectorCode code, IReadOnlyList<LaneComparison> comparisons)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(comparisons);
        for (var index = 0; index < comparisons.Count; index++)
        {
            var comparison = comparisons[index];
            var method = _methodNames.Select(comparison.Relation, comparison.Unordered);
            code.Value(comparison.Left);
            code.Value(comparison.Right);
            code.Call(_methods.Resolve(VectorLoopMethod.Binary(method.Name), code.Lane));
            if (method.Complemented) code.Call(_methods.Resolve(new VectorLoopOperator("op_OnesComplement"), code.Lane));
            if (index != 0) code.Call(_methods.Resolve(new VectorLoopOperator("op_BitwiseAnd"), code.Lane));
        }
    }
}

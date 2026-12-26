// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A lane matches when any lane's comparison holds or, for a complemented one, unless every lane's does: one comparison and
// one test of its lanes, without the complement.
internal sealed class LaneMatchBranchEmitter(IVectorLoopMethodResolver methods, ILaneComparisonMethodSelector comparisons) :
    ILaneMatchBranchEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILaneComparisonMethodSelector _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public void Emit(ElementwiseVectorCode code, LaneComparison comparison, CilOperand.BranchTarget target)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(target);
        var method = _comparisons.Select(comparison.Relation, comparison.Unordered);
        code.Value(comparison.Left);
        code.Value(comparison.Right);
        code.Call(_methods.Resolve(VectorLoopMethod.Binary(method.Name + (method.Complemented ? "All" : "Any")), code.Lane));
        code.Add(method.Complemented ? CilOperation.BranchIfFalse : CilOperation.BranchIfTrue, target);
    }
}

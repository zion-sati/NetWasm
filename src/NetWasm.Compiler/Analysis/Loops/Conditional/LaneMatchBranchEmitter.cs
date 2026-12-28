// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// One comparison is tested as it is made: a lane matches when any lane's holds or, for a complemented one, unless every
// lane's does, without the complement. Several make a mask first, and a lane matches unless the whole mask is clear: a set lane
// is not a number for floating lanes, so it equals no zero either.
internal sealed class LaneMatchBranchEmitter(
    IVectorLoopMethodResolver methods,
    ILaneComparisonMethodSelector methodNames,
    ILaneMaskEmitter masks) : ILaneMatchBranchEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILaneComparisonMethodSelector _methodNames = methodNames ?? throw new ArgumentNullException(nameof(methodNames));
    private readonly ILaneMaskEmitter _masks = masks ?? throw new ArgumentNullException(nameof(masks));

    public ImmutableArray<CilInstruction> Emit(ElementwiseVectorCode code, IReadOnlyList<LaneComparison> comparisons, CilOperand.BranchTarget target)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(comparisons);
        ArgumentNullException.ThrowIfNull(target);
        if (comparisons is [var comparison])
        {
            var single = new EmittedCode(code);
            var method = _methodNames.Select(comparison.Relation, comparison.Unordered);
            code.Value(comparison.Left);
            code.Value(comparison.Right);
            code.Call(_methods.Resolve(VectorLoopMethod.Binary(method.Name + (method.Complemented ? "All" : "Any")), code.Lane));
            code.Add(method.Complemented ? CilOperation.BranchIfFalse : CilOperation.BranchIfTrue, target);
            return single.Take();
        }
        var clear = Zero(code.Lane.StackKind);
        code.Hoist(clear);
        var emitted = new EmittedCode(code);
        _masks.Emit(code, comparisons);
        code.Value(clear);
        code.Call(_methods.Resolve(VectorLoopMethod.Binary("EqualsAll"), code.Lane));
        code.Add(CilOperation.BranchIfFalse, target);
        return emitted.Take();
    }

    private static Invariant Zero(CliValueKind kind) => new(kind switch
    {
        CliValueKind.I4 => [Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0))],
        CliValueKind.I8 => [Instruction(CilOperation.LoadInt64, new CilOperand.ConstantI8(0))],
        CliValueKind.F4 => [Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Instruction(CilOperation.ConvertFloat32, new CilOperand.None())],
        _ => [Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Instruction(CilOperation.ConvertFloat64, new CilOperand.None())],
    }, kind);
}

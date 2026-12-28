// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// x = x + value, x | value or x ^ value: a lane that does not match folds 0, which changes none of them. A count, adding 1,
// subtracts the mask itself, whose matching lanes are -1. Each operation is associative and commutative, wrapping addition
// too, so the lanes fold in any order.
internal sealed class WrappingLaneFoldEmitter(IVectorLoopMethodResolver methods, IMatchingLanesEmitter matching) : ILaneFoldEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMatchingLanesEmitter _matching = matching ?? throw new ArgumentNullException(nameof(matching));

    public LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(fold);
        var counts = mask >= 0 && fold.Fold is { Operation: CilOperation.Add, Value: Linear { Scale: 0, Offset: 1 } };
        var partial = code.NewLocal(code.VectorType);
        var emitted = new EmittedCode(code);
        if (!counts) code.Hoist(fold.Fold.Value);
        code.Constant(0);
        if (code.Lane.StackKind == CliValueKind.I8) code.Add(CilOperation.ConvertInt64);
        code.Call(_methods.Resolve(VectorLoopMethod.Broadcast, code.Lane));
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(partial));
        var begin = emitted.Take();

        code.Add(CilOperation.LoadLocal, new CilOperand.Index(partial));
        if (counts) code.Add(CilOperation.LoadLocal, new CilOperand.Index(mask));
        else _matching.Emit(code, fold.Fold.Value, mask);
        code.Call(_methods.Resolve(new VectorLoopOperator(counts ? "op_Subtraction" : ElementwiseCil.Operator(fold.Fold.Operation)), code.Lane));
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(partial));
        var step = emitted.Take();

        code.Reduce([(fold.Fold, partial)]);
        return new LaneFoldCode(begin, step, [], emitted.Take());
    }
}

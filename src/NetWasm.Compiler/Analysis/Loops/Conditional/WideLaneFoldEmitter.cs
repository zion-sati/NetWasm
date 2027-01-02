// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// x = x + (long)value: the matching lanes, 0 for the others, sign extended and added as 64-bit lanes, which wrap as x does.
internal sealed class WideLaneFoldEmitter(IMatchingLanesEmitter matching, IWideLaneSumEmitter sums) : ILaneFoldEmitter
{
    private readonly IMatchingLanesEmitter _matching = matching ?? throw new ArgumentNullException(nameof(matching));
    private readonly IWideLaneSumEmitter _sums = sums ?? throw new ArgumentNullException(nameof(sums));

    public LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(fold);
        var emitted = new EmittedCode(code);
        var lanes = code.NewLocal(code.VectorType);
        var sum = _sums.Emit(code, lanes);
        code.Hoist(fold.Fold.Value);
        code.Emit(sum.Begin);
        var begin = emitted.Take();

        _matching.Emit(code, fold.Fold.Value, mask);
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(lanes));
        code.Emit(sum.Add);
        var step = emitted.Take();

        code.Add(CilOperation.LoadLocal, new CilOperand.Index(fold.Fold.Local));
        code.Emit(sum.Push);
        code.Add(CilOperation.Add);
        code.Add(CilOperation.StoreLocal, new CilOperand.Index(fold.Fold.Local));
        return new LaneFoldCode(begin, step, [], emitted.Take());
    }
}

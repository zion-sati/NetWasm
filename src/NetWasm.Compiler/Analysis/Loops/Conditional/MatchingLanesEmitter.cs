// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class MatchingLanesEmitter(IVectorLoopMethodResolver methods) : IMatchingLanesEmitter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public void Emit(ElementwiseVectorCode code, ElementwiseNode value, int mask)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(value);
        code.Value(value);
        if (mask < 0) return;
        code.Add(CilOperation.LoadLocal, new CilOperand.Index(mask));
        code.Call(_methods.Resolve(new VectorLoopOperator("op_BitwiseAnd"), code.Lane));
    }
}

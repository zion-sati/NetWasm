// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal sealed class LoopConditionCallDecider : ILoopConditionCallDecider
{
    public bool ConditionsLoop(CilMethodBody body, int call)
    {
        ArgumentNullException.ThrowIfNull(body);
        var next = call + 1;
        while (next < body.Instructions.Length && body.Instructions[next].Operation == CilOperation.Nop) next++;
        return next < body.Instructions.Length &&
            body.Instructions[next] is { Operation: CilOperation.BranchIfTrue, Operand: CilOperand.BranchTarget target } &&
            target.Offset <= body.Instructions[call].Offset;
    }
}

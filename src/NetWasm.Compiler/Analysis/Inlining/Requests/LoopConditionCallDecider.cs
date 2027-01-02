// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal sealed class LoopConditionCallDecider : ILoopConditionCallDecider
{
    public bool ConditionsLoop(CilMethodBody body, ImmutableArray<(int Start, int End)> loops, int call)
    {
        ArgumentNullException.ThrowIfNull(body);
        var next = call + 1;
        while (next < body.Instructions.Length && body.Instructions[next].Operation == CilOperation.Nop) next++;
        if (next == body.Instructions.Length ||
            body.Instructions[next] is not
            {
                Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse,
                Operand: CilOperand.BranchTarget { Offset: var target },
            } branch)
        {
            return false;
        }
        var offset = body.Instructions[call].Offset;
        return branch.Operation == CilOperation.BranchIfTrue && target <= offset ||
            loops.Any(loop => loop.Start <= offset && offset <= loop.End && target > loop.End);
    }
}

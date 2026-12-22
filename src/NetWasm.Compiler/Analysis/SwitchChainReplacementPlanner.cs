// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class SwitchChainReplacementPlanner : ISwitchChainReplacementPlanner
{
    public ImmutableArray<ReplacementInstruction> Plan(int cases, int[] targets, int[] distinct, CilInstruction finalPop, int local) =>
        distinct.Length == 1
            ? [
                new(CilOperation.LoadInt32, new CilOperand.ConstantI4(cases)),
                new(CilOperation.BranchIfLessThanUnsigned, new CilOperand.BranchTarget(distinct[0])),
                new(CilOperation.Branch, new CilOperand.BranchTarget(finalPop.NextOffset)),
            ]
            : BitTest(cases, targets, distinct, finalPop.Offset, local);

    private static ImmutableArray<ReplacementInstruction> BitTest(int cases, int[] targets, int[] distinct, int finalPop, int local)
    {
        var mask = 0u;
        for (var index = 0; index < cases; index++)
        {
            if (targets[index] == distinct[0]) mask |= 1u << index;
        }
        return
        [
            new(CilOperation.Duplicate, new CilOperand.None()),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(cases)),
            // Out of range: the final pop removes the value and falls into the default.
            new(CilOperation.BranchIfGreaterThanOrEqualUnsigned, new CilOperand.BranchTarget(finalPop)),
            // In range, so narrowing a native integer loses nothing.
            new(CilOperation.ConvertInt32, new CilOperand.None()),
            new(CilOperation.StoreLocal, new CilOperand.Index(local)),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(unchecked((int)mask))),
            new(CilOperation.LoadLocal, new CilOperand.Index(local)),
            new(CilOperation.ShiftRightUnsigned, new CilOperand.None()),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            new(CilOperation.BitwiseAnd, new CilOperand.None()),
            new(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(distinct[0])),
            new(CilOperation.Branch, new CilOperand.BranchTarget(distinct[1])),
        ];
    }
}

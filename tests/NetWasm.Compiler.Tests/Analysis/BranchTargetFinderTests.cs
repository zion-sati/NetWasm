// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class BranchTargetFinderTests
{
    // A branch's target is where control arrives other than by falling through; no other operand names one.
    [Fact]
    public void BranchesNameTheirTargets()
    {
        CilInstruction[] instructions =
        [
            new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
            new(1, 2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            new(2, 3, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            new(3, 4, CilOperation.LoadLocal, new CilOperand.Index(2)),
            new(4, 5, CilOperation.Return, new CilOperand.None()),
        ];

        Assert.Equal([4, 6], new BranchTargetFinder().Find([.. instructions]).Order());
    }

    [Fact]
    public void InstructionsWithoutABranchNameNone() =>
        Assert.Empty(new BranchTargetFinder().Find([new(0, 1, CilOperation.Return, new CilOperand.None())]));
}

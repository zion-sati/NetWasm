// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests;

// The split-call matcher asks whether the code that computes a call's arguments is entered from outside it, which would
// let another value in (a conditional's other arm). IncomingBranches answers from the branches read once per body.
public sealed class CodeSplittingIncomingBranchesTests
{
    // Each instruction is one byte long, so an instruction's offset is its index.
    private static ImmutableArray<CilInstruction> Body(params (CilOperation Operation, CilOperand Operand)[] instructions) =>
        [.. instructions.Select((instruction, index) =>
            new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand))];

    private static (CilOperation, CilOperand) Plain(CilOperation operation) => (operation, new CilOperand.None());

    [Fact]
    public void ABranchFromBeforeTheRangeIntoItEntersIt()
    {
        var branches = new IncomingBranches(Body(
            (CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Plain(CilOperation.LoadNull),
            Plain(CilOperation.LoadNull),
            Plain(CilOperation.LoadNull),
            Plain(CilOperation.Return)));

        Assert.True(branches.EnteredFromOutside(1, 4));
        // The range's first instruction may be a branch's target: only what follows it counts.
        Assert.False(branches.EnteredFromOutside(3, 4));
        Assert.False(branches.EnteredFromOutside(0, 4));
    }

    [Fact]
    public void ABranchFromAfterTheRangeBackIntoItEntersIt()
    {
        var branches = new IncomingBranches(Body(
            Plain(CilOperation.LoadNull),
            Plain(CilOperation.LoadNull),
            Plain(CilOperation.Pop),
            (CilOperation.Branch, new CilOperand.BranchTarget(1))));

        Assert.True(branches.EnteredFromOutside(0, 2));
        Assert.False(branches.EnteredFromOutside(1, 3));
    }

    [Fact]
    public void ASwitchTargetEntersTheRangeAndABranchInsideItDoesNot()
    {
        var branches = new IncomingBranches(Body(
            (CilOperation.Switch, new CilOperand.SwitchTargets([5, 3])),
            Plain(CilOperation.LoadNull),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Plain(CilOperation.LoadNull),
            Plain(CilOperation.LoadNull),
            Plain(CilOperation.Return),
            // A target past the body names no instruction.
            (CilOperation.Branch, new CilOperand.BranchTarget(99))));

        Assert.True(branches.EnteredFromOutside(1, 4));
        Assert.False(branches.EnteredFromOutside(0, 4));
        Assert.False(branches.EnteredFromOutside(-1, 0));
    }
}

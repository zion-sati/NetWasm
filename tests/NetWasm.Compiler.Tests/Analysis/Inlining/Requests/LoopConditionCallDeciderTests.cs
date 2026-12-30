// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining.Requests;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Requests;

public sealed class LoopConditionCallDeciderTests
{
    private readonly LoopConditionCallDecider _decider = new();

    [Theory]
    [InlineData("BranchIfTrue", 0, true)]
    [InlineData("BranchIfTrue", 1, true)]
    [InlineData("BranchIfTrue", 4, false)]
    [InlineData("BranchIfFalse", 0, false)]
    [InlineData("Pop", 0, false)]
    public void ABackwardBrtruePastNopsGoesRoundOnItsResult(string next, int target, bool conditions)
    {
        var operation = Enum.Parse<CilOperation>(next);
        var body = Body([],
        [
            I(0, CilOperation.Nop), I(1, CilOperation.Call, Of(Instance("MoveNext", true))), I(2, CilOperation.Nop),
            I(3, operation, operation == CilOperation.Pop ? null : Target(target)), I(4, CilOperation.Return),
        ]);

        Assert.Equal(conditions, _decider.ConditionsLoop(body, LoopSpans.Of(body), 1));
    }

    // The loop is 1 to 6 and the one around it 0 to 8: a loop that tests at its top ends with a branch past its last instruction.
    [Theory]
    [InlineData("BranchIfFalse", 7, true)]
    [InlineData("BranchIfTrue", 7, true)]
    [InlineData("BranchIfFalse", 9, true)]
    [InlineData("BranchIfFalse", 6, false)]
    [InlineData("BranchIfFalse", 5, false)]
    [InlineData("BranchIfFalse", 1, false)]
    [InlineData("Branch", 7, false)]
    [InlineData("BranchIfFalse", 7, false, false)]
    public void ABranchOutOfALoopEndsItOnItsResult(string next, int target, bool conditions, bool loops = true)
    {
        var body = Body([],
        [
            I(0, CilOperation.Nop), I(1, CilOperation.Nop), I(2, CilOperation.Call, Of(Instance("MoveNext", true))), I(3, CilOperation.Nop),
            I(4, Enum.Parse<CilOperation>(next), Target(target)), I(5, CilOperation.Nop), I(6, loops ? CilOperation.Branch : CilOperation.Nop, loops ? Target(1) : null),
            I(7, CilOperation.Nop), I(8, loops ? CilOperation.Branch : CilOperation.Nop, loops ? Target(0) : null), I(9, CilOperation.Return),
        ]);

        Assert.Equal(conditions, _decider.ConditionsLoop(body, LoopSpans.Of(body), 2));
    }

    // Neither the loop that ends before the call nor the one after it repeats the call.
    [Fact]
    public void ABranchPastALoopTheCallIsNotInEndsNone()
    {
        var body = Body([],
        [
            I(0, CilOperation.Branch, Target(0)), I(1, CilOperation.Call, Of(Instance("MoveNext", true))), I(2, CilOperation.BranchIfFalse, Target(4)),
            I(3, CilOperation.Branch, Target(3)), I(4, CilOperation.Return),
        ]);

        Assert.False(_decider.ConditionsLoop(body, LoopSpans.Of(body), 1));
    }

    [Fact]
    public void ACallAtTheEndConditionsNothing()
    {
        Assert.False(_decider.ConditionsLoop(Body([], [I(0, CilOperation.Call), I(1, CilOperation.Nop)]), [], 0));
        Assert.Throws<ArgumentNullException>(() => _decider.ConditionsLoop(null!, [], 0));
    }
}

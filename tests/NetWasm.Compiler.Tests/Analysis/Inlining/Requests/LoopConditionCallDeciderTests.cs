// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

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

        Assert.Equal(conditions, _decider.ConditionsLoop(body, 1));
    }

    [Fact]
    public void ACallAtTheEndConditionsNothing()
    {
        Assert.False(_decider.ConditionsLoop(Body([], [I(0, CilOperation.Call), I(1, CilOperation.Nop)]), 0));
        Assert.Throws<ArgumentNullException>(() => _decider.ConditionsLoop(null!, 0));
    }
}

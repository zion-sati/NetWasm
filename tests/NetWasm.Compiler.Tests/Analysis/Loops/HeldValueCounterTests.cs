// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class HeldValueCounterTests
{
    private static readonly HeldValueCounter Counter = new(LocalValues.LocalValueFixtures.Graphs, LocalValues.LocalValueFixtures.Stacks);

    [Fact]
    public void CountsWhatEarlierInstructionsLeftOnTheStack()
    {
        var body = new IntegerCode().Arg(0).Arg(1).Go(CilOperation.Branch, "on").Label("on").Op(CilOperation.Add).Op(CilOperation.Return).Body();

        Assert.Equal([0, 1, 2, 2, 1], Enumerable.Range(0, 5).Select(index => Counter.Count(body, index)));
    }

    [Fact]
    public void SaysNothingOfCodeThatNothingReaches()
    {
        var body = new IntegerCode().Arg(0).Op(CilOperation.Return).Arg(1).Op(CilOperation.Return).Body();

        Assert.Null(Counter.Count(body, 2));
        Assert.Equal(1, Counter.Count(body, 1));
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Counter.Count(null!, 0));
}

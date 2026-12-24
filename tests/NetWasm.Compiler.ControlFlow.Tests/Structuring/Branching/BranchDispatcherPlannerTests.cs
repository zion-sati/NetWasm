// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching.BranchingGraphs;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// The blocks and the join of a branch structured as a dispatcher.
public sealed class BranchDispatcherPlannerTests
{
    [Fact]
    public void TheDispatcherHoldsWhatTheBranchReachesAndRejoinsWhereItsAnalyzedExitsDo()
    {
        var il = Chain();
        var state = State(il);
        int Of(string label) => Block(state, il, label);
        var reachable = new FixedReachableBlocks(new() { [Of("c0")] = [Of("c0"), Of("c1"), Of("c2"), Of("b0")] });
        var joins = new FixedJoins(77);

        // c0 is not among the analyzed blocks, as a loop's continue target; b1, an exit, is not either.
        var dispatcher = new BranchDispatcherPlanner(reachable, joins).Plan(state, Of("c0"),
            new(new(Of("c1"), Of("b0")), 99, [Of("c1"), Of("c2"), Of("b0"), Of("b2"), Of("end"), Of("join")], Overlaps: true));

        Assert.Equal(new[] { Of("c0"), Of("c1"), Of("c2"), Of("b0") }.Order(), dispatcher.Component.Order());
        Assert.Equal(77, dispatcher.Join);
        var analyzed = new[] { Of("c1"), Of("c2"), Of("b0"), Of("b2"), Of("end"), Of("join") };
        Assert.Equal([(Of("c0"), (int?)99, string.Join(",", analyzed.Append(Of("c0")).Order()))], reachable.Searches);
        Assert.Equal([(string.Join(",", new[] { Of("b2"), Of("end"), Of("join") }.Order()), (int?)99, string.Join(",", analyzed.Order()))],
            joins.Searches);
    }
}

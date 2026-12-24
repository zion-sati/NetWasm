// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching.BranchingGraphs;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// The links of an else-if chain.
public sealed class ElseIfChainFinderTests
{
    private readonly Il _il = Chain();

    [Fact]
    public void EachConditionTheOneBeforeAloneEntersIsALink()
    {
        var state = State(_il);

        var links = Find(state, _il);

        Assert.Equal(
        [
            new(state.Graph.GetBlock(Of(state, "c0")), Of(state, "b0"), BodyReachesJoin: true, ContinuesWhenTrue: true, Of(state, "c1")),
            new(state.Graph.GetBlock(Of(state, "c1")), Of(state, "b1"), BodyReachesJoin: false, ContinuesWhenTrue: false, Of(state, "c2")),
        ], links);
    }

    [Fact]
    public void AnArmThatIsTheJoinOrReservedOrNotAllowedContinuesNoChain()
    {
        var state = State(_il);

        Assert.Empty(Find(state, _il, join: "c1"));
        Assert.Empty(Find(state, _il, without: "c1"));

        state.DispatchersByNode[Of(state, "c1")] = [];
        Assert.Empty(Find(state, _il));
    }

    [Fact]
    public void AConditionEnteredFromElsewhereContinuesNoChain()
    {
        var il = Chain(bodyTarget: "c1");

        Assert.Empty(Find(State(il), il));
    }

    [Fact]
    public void AConditionWhoseTargetsAreOneBlockContinuesNoChain()
    {
        var state = State(_il);
        var c1 = Of(state, "c1");

        Assert.Empty(Find(state, _il, new ArmsOf(c1, new(8, 8))));
    }

    // Without its body among the allowed blocks an arm is not a closed region: c0's false arm, then c1's true one.
    [Theory]
    [InlineData("b0", 0)]
    [InlineData("b1", 1)]
    public void AnArmThatIsNotAClosedRegionEndsTheChain(string body, int links) =>
        Assert.Equal(links, Find(State(_il), _il, without: body).Count);

    // The chain takes no edge into the active loop's targets as an exit of the arm that needs the join.
    [Fact]
    public void AnArmThatIsTheLoopsExitDoesNotReachTheJoin()
    {
        var state = State(_il);
        state.LoopExitTargets.Push(Of(state, "b0"));

        Assert.False(Find(state, _il)[0].BodyReachesJoin);
    }

    private static int Block(ControlFlowStructuringState state, Il il, string label) => BranchingGraphs.Block(state, il, label);

    private int Of(ControlFlowStructuringState state, string label) => Block(state, _il, label);

    private static IReadOnlyList<ElseIfLink> Find(ControlFlowStructuringState state, Il il, IConditionalArmsReader? arms = null,
        string join = "join", string? without = null)
    {
        var allowed = state.Graph.ReachableBlocks;
        if (without is not null)
        {
            allowed = allowed.Remove(Block(state, il, without));
        }
        return new ElseIfChainFinder(arms ?? new ArmsOf(-1, default), new RegionTerminalFinder(), new ReservedBlockClassifier(),
            new ClosedRegionFinder(new ReservedBlockClassifier())).Find(state, state.Graph.Entry,
            Arms(state.Graph, state.Graph.Entry.Index)!.Value, Block(state, il, join), allowed);
    }

    // The graph's arms, but for one block.
    private sealed class ArmsOf(int changed, ConditionalArms arms) : IConditionalArmsReader
    {
        public ConditionalArms? Read(ControlFlowGraph graph, BasicBlock block) =>
            block.Index == changed ? arms : Arms(graph, block.Index);
    }
}

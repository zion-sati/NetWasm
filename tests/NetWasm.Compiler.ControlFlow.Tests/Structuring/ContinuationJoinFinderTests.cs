// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ContinuationJoinFinderTests
{
    private readonly Candidates _candidates = new();
    private readonly Paths _paths = new();
    private readonly Joins _joins = new();

    [Fact]
    public void EveryPartAGraphAndADispatcherAreNeeded()
    {
        Assert.Throws<ArgumentNullException>("candidates", () => new ContinuationJoinFinder(null!, _paths, _joins));
        Assert.Throws<ArgumentNullException>("paths", () => new ContinuationJoinFinder(_candidates, null!, _joins));
        Assert.Throws<ArgumentNullException>("joins", () => new ContinuationJoinFinder(_candidates, _paths, null!));
        var finder = new ContinuationJoinFinder(_candidates, _paths, _joins);
        Assert.Throws<ArgumentNullException>("graph", () => { finder.Find(null!, new([6], 6, 9)); });
        Assert.Throws<ArgumentNullException>("pending", () => { finder.Find(State().Graph, null!); });
    }

    [Fact]
    public void CodeThatEndsBeforeTheMethodGoesOnThere()
    {
        Assert.Equal(9, Find([6, 7], MethodEnd - 1));

        Assert.Null(_candidates.Exits);
    }

    // The block of each target once, over all the blocks that run: 3 never does.
    [Fact]
    public void OtherCodeGoesOnWhereItsBlocksMeet()
    {
        _candidates.Ranked = [8];

        Assert.Equal(8, Find([6, 7, 6], MethodEnd));

        Assert.Equal("6,7", _candidates.Exits);
        Assert.Empty(_candidates.Loop!);
        Assert.Equal([0, 1, 2, 4, 5, 6, 7, 8, 9], _candidates.Allowed!.Order());
        Assert.Equal(["6-8", "7-8"], _paths.Asked);
    }

    // The nearest block to which every target's code comes, and before which the dispatcher can end: no later one is
    // looked at.
    [Theory]
    [InlineData(-1, -1, 8, 1)]
    [InlineData(8, -1, 9, 1)]
    [InlineData(-1, 8, 9, 2)]
    [InlineData(8, 9, 5, 2)]
    public void TheNearestBlockBothVerifiersTakeIsTheJoin(int notReached, int notLeftOut, int join, int joinsAsked)
    {
        _candidates.Ranked = [8, 9, 5];
        _paths.Refused = (7, notReached);
        _joins.Refused = notLeftOut;

        Assert.Equal(join, Find([6, 7], MethodEnd));

        Assert.Equal(joinsAsked, _joins.Asked);
    }

    [Fact]
    public void CodeThatMeetsNowhereHasNoJoin()
    {
        _candidates.Ranked = [8];
        _joins.Refused = 8;

        Assert.Null(Find([6, 7], MethodEnd));
    }

    // The ways out of the first protected block meet at the start of the third, not at the block in it where an if's arms do.
    [Fact]
    public void AProtectedBlockAfterTheJoinIsWhole()
    {
        var graph = ContinuationJoinVerifierTests.AnIfInAProtectedBlock();

        var join = new ContinuationJoinFinder(new ExitJoinCandidateRanker(), new ExitJoinPathVerifier(), new ContinuationJoinVerifier())
            .Find(graph, new([3, 8], 3, graph.MethodBody.Instructions[^1].NextOffset));

        Assert.Equal(9, graph.GetBlock(join!.Value).StartOffset);
    }

    private int? Find(ImmutableArray<int> targets, int end) =>
        new ContinuationJoinFinder(_candidates, _paths, _joins).Find(State(3).Graph, new(targets, 6, end));

    private sealed class Candidates : IExitJoinCandidateRanker
    {
        public int[] Ranked { get; set; } = [];

        public string? Exits { get; private set; }

        public ImmutableHashSet<int>? Loop { get; private set; }

        public ImmutableHashSet<int>? Allowed { get; private set; }

        public IEnumerable<int> Rank(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
            ImmutableHashSet<int> allowed)
        {
            (Exits, Loop, Allowed) = (string.Join(",", exits), loop, allowed);
            return Ranked;
        }
    }

    private sealed class Paths : IExitJoinPathVerifier
    {
        public (int Exit, int Join) Refused { get; set; } = (-1, -1);

        public List<string> Asked { get; } = [];

        public bool Verify(ControlFlowGraph graph, int exit, int join, ImmutableHashSet<int> loop, ImmutableHashSet<int> allowed)
        {
            Asked.Add($"{exit}-{join}");
            return (exit, join) != Refused;
        }
    }

    private sealed class Joins : IContinuationJoinVerifier
    {
        public int Refused { get; set; } = -1;

        public int Asked { get; private set; }

        public bool Verify(ControlFlowGraph graph, PendingContinuationDispatcher pending, int join)
        {
            Asked++;
            return join != Refused;
        }
    }
}

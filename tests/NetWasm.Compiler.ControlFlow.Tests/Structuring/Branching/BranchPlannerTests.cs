// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching.BranchingGraphs;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// Where a branch's arms rejoin and whether they overlap.
public sealed class BranchPlannerTests
{
    private static readonly ConditionalArms Arms = new(1, 2);
    private readonly ControlFlowStructuringState _state = State(Chain());
    private readonly Selections _selections = new() { Selection = new(7, [1, 2, 3], [], []) };
    private readonly Exits _exits = new();
    private readonly FixedJoins _joins = new(9);
    private readonly Overlaps _overlaps = new();
    private ImmutableHashSet<int>? _dispatcher;

    private PlannedBranch Plan() =>
        new BranchPlanner(_selections, new Dispatchers(_dispatcher), _exits, _joins, _overlaps).Plan(_state, Arms, 8, [1, 2, 3, 4]);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithNoDispatcherReachedTheSelectedJoinStays(bool overlaps)
    {
        _overlaps.Result = overlaps;

        var branch = Plan();

        Assert.Equal((Arms, 7, overlaps), (branch.Arms, branch.Join, branch.Overlaps));
        Assert.Same(_selections.Selection.AnalysisBlocks, branch.AnalysisBlocks);
        Assert.Equal([(1, 2, 7)], _overlaps.Asked);
        Assert.Empty(_joins.Searches);
    }

    [Fact]
    public void TheJoinIsSelectedWithTheInnermostLoopsTargets()
    {
        Plan();

        var outside = _selections.Request!;
        Assert.Equal((1, 2, 8, null, null), (outside.First, outside.Second, outside.Stop, outside.ContinueTarget, outside.BreakTarget));
        Assert.Equal([1, 2, 3, 4], outside.AllowedBlocks.Order());

        _state.LoopContinueTargets.Push(0);
        _state.LoopContinueTargets.Push(5);
        _state.LoopExitTargets.Push(0);
        _state.LoopExitTargets.Push(6);
        Plan();

        Assert.Equal((5, 6), (_selections.Request!.ContinueTarget, _selections.Request.BreakTarget));
    }

    [Fact]
    public void AReachedDispatcherMovesTheJoinToWhereItsExitsRejoin()
    {
        _dispatcher = [0];

        var branch = Plan();

        Assert.Equal(9, branch.Join);
        Assert.Equal(_state.Graph.Successors[0].Order(), _exits.Successors!.Order());
        Assert.Equal([1, 2, 3], _exits.Allowed!.Order());
        Assert.Equal([("40,41", 8, "1,2,3")], _joins.Searches);
        Assert.Equal([(1, 2, 9)], _overlaps.Asked);
    }

    [Fact]
    public void ArmsProvenToSplitDoNotOverlapUnlessTheJoinMoved()
    {
        _selections.Selection = new(7, [1, 2, 3], [], [3]);
        _overlaps.Result = true;

        Assert.False(Plan().Overlaps);
        Assert.Empty(_overlaps.Asked);

        _dispatcher = [0];

        Assert.True(Plan().Overlaps);
    }

    private sealed class Selections : IBranchJoinSelector
    {
        public required BranchJoinSelection Selection { get; set; }

        public BranchJoinSelectionRequest? Request { get; private set; }

        public BranchJoinSelection Select(BranchJoinSelectionRequest request)
        {
            Request = request;
            return Selection;
        }
    }

    private sealed class Dispatchers(ImmutableHashSet<int>? dispatcher) : IReachedDispatcherFinder
    {
        public ImmutableHashSet<int>? Find(ControlFlowStructuringState state, ConditionalArms arms, int? join, ImmutableHashSet<int> allowed) =>
            (arms, join) == (Arms, 7) ? dispatcher : throw new InvalidOperationException();
    }

    private sealed class Exits : IDispatcherExitSelector
    {
        public int[]? Successors { get; private set; }

        public int[]? Allowed { get; private set; }

        public int[] Select(IEnumerable<int> successors, IEnumerable<int> allowed)
        {
            (Successors, Allowed) = ([.. successors], [.. allowed]);
            return [40, 41];
        }
    }

    private sealed class Overlaps : IBranchReachabilityOverlapClassifier
    {
        public bool Result { get; set; }

        public List<(int First, int Second, int? Stop)> Asked { get; } = [];

        public bool Classify(ControlFlowStructuringState state, int first, int second, int? stop, ImmutableHashSet<int> allowed)
        {
            Asked.Add((first, second, stop));
            return Result;
        }
    }
}

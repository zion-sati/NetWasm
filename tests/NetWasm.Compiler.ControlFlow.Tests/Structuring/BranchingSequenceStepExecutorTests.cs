// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// Which of its actors structures a branch, and where the sequence goes on.
public sealed class BranchingSequenceStepExecutorTests
{
    private readonly ControlFlowStructuringState _state = BranchingGraphs.State(BranchingGraphs.Chain());
    private readonly StructuredControlFlowBuilderProbe _builder = new();
    private readonly RecordingConditionals _conditionals = new();
    private readonly HashSet<int> _path = [8];
    private readonly ImmutableArray<StructuredRegionDraft>.Builder _regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
    private readonly Actors _actors = new();

    private StructuredSequenceStepResult Execute() =>
        new BranchingSequenceStepExecutor(_actors, _actors, _actors, _actors, _actors, _conditionals)
            .Execute(_builder, _state, 0, 7, [1, 2], _path, _regions);

    [Fact]
    public void ABlockWithNoArmsIsNotHandled()
    {
        _actors.Arms = null;

        Assert.Equal(new(StructuredSequenceStepDisposition.NotHandled, 0), Execute());
        Assert.Empty(_regions);
    }

    [Fact]
    public void ArmsThatAreOneBlockAreAnEmptyIf()
    {
        _actors.Arms = new(3, 3);

        Assert.Equal(new(StructuredSequenceStepDisposition.Continue, 3), Execute());

        var conditional = Assert.IsType<StructuredIfDraft>(Assert.Single(_regions));
        Assert.Empty(conditional.WhenTrue.Regions);
        Assert.Empty(conditional.WhenFalse.Regions);
        Assert.Equal(0, _builder.CallCount);
    }

    [Fact]
    public void AnOverlappingBranchIsADispatcher()
    {
        _actors.Join = 5;
        _actors.Overlaps = true;

        Assert.Equal(new(StructuredSequenceStepDisposition.Continue, 6), Execute());

        Assert.Same(_builder.DispatcherResult, Assert.Single(_regions));
        var call = Assert.Single(_builder.DispatcherCalls);
        Assert.Equal((0, 6), (call.Entry, call.ExitStop));
        Assert.Same(_actors.Component, call.Component);
        Assert.Equal([1, 2], call.Allowed.Order());
        Assert.Equal(_path, call.Path);
        Assert.NotSame(_path, call.Path);
    }

    [Fact]
    public void AChainIsStructuredWhole()
    {
        _actors.Join = 5;
        _actors.Links = [new(_state.Graph.Entry, 1, true, true, 2)];

        Assert.Equal(new(StructuredSequenceStepDisposition.Continue, 5), Execute());

        Assert.Same(_actors.Chain, Assert.Single(_regions));
        Assert.Equal((5, 5), (_actors.FoundWithJoin, _actors.StructuredWithJoin));
        Assert.Empty(_conditionals.Blocks);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(null)]
    public void AnyOtherBranchIsAnIfOfItsArms(int? join)
    {
        _actors.Join = join;

        Assert.Equal(new(StructuredSequenceStepDisposition.Continue, join), Execute());

        Assert.Equal([1, 2], _builder.SequenceCalls.Select(call => call.Start));
        Assert.All(_builder.SequenceCalls, call =>
        {
            Assert.Equal(join, call.Stop);
            Assert.Equal(_path, call.Path);
            Assert.NotSame(_path, call.Path);
        });
        Assert.IsType<StructuredIfDraft>(Assert.Single(_regions));
        Assert.Equal([0], _conditionals.Blocks);
        Assert.Equal(join, _actors.FoundWithJoin);
    }

    // The branch each test describes.
    private sealed class Actors : IConditionalArmsReader, IBranchPlanner, IBranchDispatcherPlanner, IElseIfChainFinder, IElseIfChainStructurer
    {
        public ConditionalArms? Arms { get; set; } = new(1, 2);

        public int? Join { get; set; }

        public bool Overlaps { get; set; }

        public ImmutableHashSet<int> Component { get; } = [0, 1];

        public IReadOnlyList<ElseIfLink> Links { get; set; } = [];

        public StructuredRegionDraft Chain { get; } = new StructuredLoopBreakDraft();

        public int? FoundWithJoin { get; private set; }

        public int? StructuredWithJoin { get; private set; }

        public ConditionalArms? Read(ControlFlowGraph graph, BasicBlock block) => Arms;

        public PlannedBranch Plan(ControlFlowStructuringState state, ConditionalArms arms, int? stop, ImmutableHashSet<int> allowed)
        {
            Assert.Equal(Arms, arms);
            Assert.Equal(7, stop);
            return new(arms, Join, allowed, Overlaps);
        }

        public BranchDispatcher Plan(ControlFlowStructuringState state, int block, PlannedBranch branch)
        {
            Assert.Equal(0, block);
            Assert.Equal(Join, branch.Join);
            return new(Component, 6);
        }

        public IReadOnlyList<ElseIfLink> Find(ControlFlowStructuringState state, BasicBlock block, ConditionalArms arms, int join,
            ImmutableHashSet<int> allowed)
        {
            FoundWithJoin = join;
            return Links;
        }

        public IEnumerable<HeapCall<object?>> Structure(IStructuredControlFlowBuilder structuredControlFlowBuilder,
            ControlFlowStructuringState state, int join, IReadOnlyList<ElseIfLink> links, ImmutableHashSet<int> allowed, HashSet<int> path)
        {
            StructuredWithJoin = join;
            Assert.Same(Links, links);
            yield return HeapCall.Return<object?>(Chain);
        }
    }
}

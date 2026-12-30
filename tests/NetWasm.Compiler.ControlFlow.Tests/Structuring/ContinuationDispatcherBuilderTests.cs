// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ContinuationDispatcherBuilderTests
{
    [Fact]
    public void ConstructorRejectsNullCollaborators()
    {
        Assert.Throws<ArgumentNullException>("reachableBlocks", () => new ContinuationDispatcherBuilder(null!, new Joins(null)));
        Assert.Throws<ArgumentNullException>("joins", () => new ContinuationDispatcherBuilder(new RecordingReachableBlockFinder(), null!));
    }

    [Fact]
    public void BuildRequiresTheStructuringBuilderAndWhatToBuild()
    {
        var actor = new ContinuationDispatcherBuilder(new RecordingReachableBlockFinder(), new Joins(null));
        var state = ControlFlowStructuringStateTestFactory.Create();

        Assert.Throws<ArgumentNullException>("structuredControlFlow", () => { Build(actor, null!, state, new([11], 11, 22)); });
        Assert.Throws<ArgumentNullException>("pending", () => { Build(actor, new RecordingStructuredControlFlowBuilder(), state, null!); });
    }

    [Fact]
    public void BuildTakesTheBlocksTheTargetsReachUpToTheEnd()
    {
        var state = ControlFlowStructuringStateTestFactory.Create();
        var controlFlow = new RecordingStructuredControlFlowBuilder(state, [11, 99]);
        var reachable = new RecordingReachableBlockFinder();
        var actor = new ContinuationDispatcherBuilder(reachable, new Joins(null));

        var result = Build(actor, controlFlow, state, new([99, 11, 99], 11, 103));

        Assert.Null(result.Join);
        Assert.Equal([11, 99], reachable.Entries);
        var call = Assert.Single(controlFlow.DispatcherCalls);
        Assert.True(call.Component.SetEquals([11, 99]));
        Assert.Superset(call.Component, call.Allowed);
        Assert.Empty(call.Path);
        Assert.True(Assert.Single(result.Dispatcher.Blocks, block => block.Block.Index == 11).IsOriginal);
        Assert.False(Assert.Single(result.Dispatcher.Blocks, block => block.Block.Index == 99).IsOriginal);
        Assert.True(state.ContinuationOwnedBlocks.SetEquals([11, 99]));
    }

    // 2 branches to 4 or 5, and both go to 7: the code ends there, at a join before the end or at the end.
    [Theory]
    [InlineData(8, 7)]
    [InlineData(7, null)]
    public void BuildStopsBeforeTheEndAndBeforeTheJoin(int end, int? join)
    {
        var graph = ExitJoinGraphs.Branching();
        var state = new ControlFlowStructuringState(new ValidatedControlFlowGraph(graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;
        var controlFlow = new RecordingStructuredControlFlowBuilder(state, []);
        var joins = new Joins(join is int offset ? Block(offset) : null);
        var pending = new PendingContinuationDispatcher([2], 2, end);

        var result = Build(new ContinuationDispatcherBuilder(new RecordingReachableBlockFinder(), joins), controlFlow, state, pending);

        Assert.Equal(join, result.Join is int block ? graph.GetBlock(block).StartOffset : null);
        Assert.Same(pending, joins.Asked);
        Assert.Equal([2, 4, 5], Assert.Single(controlFlow.DispatcherCalls).Allowed.Select(at => graph.GetBlock(at).StartOffset).Order());
    }

    private sealed class RecordingStructuredControlFlowBuilder : SynchronousStructuredControlFlowBuilder
    {
        private readonly StructuredDispatcherDraft _result;

        public RecordingStructuredControlFlowBuilder(
            ControlFlowStructuringState? state = null,
            ImmutableArray<int> blocks = default)
        {
            _result = new StructuredDispatcherDraft(
                null,
                state is null
                    ? []
                    : [.. blocks.Select((block, index) => new StructuredDispatcherBlockDraft(
                        state.Graph.GetBlock(block),
                        null,
                        null)
                    {
                        IsOriginal = index == 0,
                    })],
                []);
        }

        public List<DispatcherCall> DispatcherCalls { get; } = [];

        public override StructuredSequenceDraft Build(
            ControlFlowStructuringState state,
            int? start,
            int? stop,
            ImmutableHashSet<int> allowed,
            HashSet<int> path) => throw new InvalidOperationException();

        public override StructuredDispatcherDraft Build(
            ControlFlowStructuringState state,
            int? entry,
            ImmutableHashSet<int> component,
            ImmutableHashSet<int> allowed,
            int? exitStop,
            HashSet<int> path)
        {
            DispatcherCalls.Add(new(component, allowed, path));
            return _result;
        }

        public sealed record DispatcherCall(
            ImmutableHashSet<int> Component,
            ImmutableHashSet<int> Allowed,
            HashSet<int> Path);
    }

    private sealed class RecordingReachableBlockFinder : IReachableBlockFinder
    {
        public List<int> Entries { get; } = [];

        public ImmutableHashSet<int> Find(
            ControlFlowStructuringState state,
            int start,
            int? stop,
            ImmutableHashSet<int> allowed) => throw new InvalidOperationException();

        public ImmutableHashSet<int> Find(
            ControlFlowGraph graph,
            int entry,
            ImmutableHashSet<int> allowed)
        {
            Entries.Add(entry);
            return [entry];
        }

        public ImmutableHashSet<int> Find(
            ControlFlowGraph graph,
            int entry,
            ImmutableHashSet<int> stops,
            ImmutableHashSet<int> allowed) => throw new InvalidOperationException();
    }

    private sealed class Joins(int? join) : IContinuationJoinFinder
    {
        public PendingContinuationDispatcher? Asked { get; private set; }

        public int? Find(ControlFlowGraph graph, PendingContinuationDispatcher pending)
        {
            Asked = pending;
            return join;
        }
    }

    private static ContinuationDispatch Build<TBuilder>(
        TBuilder builder,
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        PendingContinuationDispatcher pending)
        where TBuilder : IContinuationDispatcherBuilder =>
        builder.Build(structuredControlFlow, state, pending);
}

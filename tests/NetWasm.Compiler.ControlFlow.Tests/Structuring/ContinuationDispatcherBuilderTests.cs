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
    public void ConstructorRejectsNullCollaborators() =>
        Assert.Equal("reachableBlocks",
            Assert.Throws<ArgumentNullException>(() => new ContinuationDispatcherBuilder(null!)).ParamName);

    [Fact]
    public void BuildRequiresTheStructuringBuilder() =>
        Assert.Equal("structuredControlFlow", Assert.Throws<ArgumentNullException>(() =>
            ((IContinuationDispatcherBuilder)new ContinuationDispatcherBuilder(new RecordingReachableBlockFinder()))
                .Build(null!, ControlFlowStructuringStateTestFactory.Create(), [11], 22)).ParamName);

    [Fact]
    public void BuildTakesTheBlocksTheTargetsReachUpToTheEnd()
    {
        var state = ControlFlowStructuringStateTestFactory.Create();
        var controlFlow = new RecordingStructuredControlFlowBuilder(state, [11, 99]);
        var reachable = new RecordingReachableBlockFinder();
        var actor = new ContinuationDispatcherBuilder(reachable);

        var result = Build(actor, controlFlow, state, [99, 11, 99], 103);

        Assert.Equal([11, 99], reachable.Entries);
        var call = Assert.Single(controlFlow.DispatcherCalls);
        Assert.True(call.Component.SetEquals([11, 99]));
        Assert.Contains(102, call.Allowed);
        Assert.Empty(call.Path);
        Assert.True(Assert.Single(result.Blocks, block => block.Block.Index == 11).IsOriginal);
        Assert.False(Assert.Single(result.Blocks, block => block.Block.Index == 99).IsOriginal);
        Assert.True(state.ContinuationOwnedBlocks.SetEquals([11, 99]));
    }

    [Fact]
    public void BuildStopsBeforeTheEnd()
    {
        var state = ControlFlowStructuringStateTestFactory.Create();
        var controlFlow = new RecordingStructuredControlFlowBuilder(state, [11]);
        var actor = new ContinuationDispatcherBuilder(new RecordingReachableBlockFinder());

        Build(actor, controlFlow, state, [11], 22);

        var allowed = Assert.Single(controlFlow.DispatcherCalls).Allowed;
        Assert.Contains(11, allowed);
        Assert.Contains(21, allowed);
        Assert.DoesNotContain(22, allowed);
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

    private static StructuredDispatcherDraft Build<TBuilder>(
        TBuilder builder,
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        IEnumerable<int> targets,
        int end)
        where TBuilder : IContinuationDispatcherBuilder =>
        builder.Build(structuredControlFlow, state, targets, end);
}

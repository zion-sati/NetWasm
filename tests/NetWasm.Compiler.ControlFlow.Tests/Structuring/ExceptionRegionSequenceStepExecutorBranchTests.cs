// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ExceptionRegionSequenceStepExecutorBranchTests
{
    [Fact]
    public void ConstructorRejectsNullCollaborators()
    {
        var overlaps = new FixedReachableSetOverlapClassifier(false);
        var boundaries = new RecordingDispatcherBoundaryClipper();
        var joins = new FixedCommonReachableBlockFinder(null);
        var reachableBlocks = new RecordingReachableBlockFinder();
        var fallthroughExits = new FixedDispatcherFallthroughExitClassifier(false);
        var dispatchers = new RecordingContinuationDispatcherBuilder();
        var entries = new ExceptionGroupEntryFinder();
        var exits = new DispatcherExitFinder();
        var dispatcherCode = new DispatcherCodeFinder();
        var factories = new (string Parameter, Func<ExceptionRegionSequenceStepExecutor> Create)[]
        {
            ("reachableSetOverlaps", () => new(null!, boundaries, joins, reachableBlocks, fallthroughExits, dispatchers, entries, exits, dispatcherCode)),
            ("dispatcherBoundaries", () => new(overlaps, null!, joins, reachableBlocks, fallthroughExits, dispatchers, entries, exits, dispatcherCode)),
            ("joins", () => new(overlaps, boundaries, null!, reachableBlocks, fallthroughExits, dispatchers, entries, exits, dispatcherCode)),
            ("reachableBlocks", () => new(overlaps, boundaries, joins, null!, fallthroughExits, dispatchers, entries, exits, dispatcherCode)),
            ("fallthroughExits", () => new(overlaps, boundaries, joins, reachableBlocks, null!, dispatchers, entries, exits, dispatcherCode)),
            ("continuationDispatchers", () => new(overlaps, boundaries, joins, reachableBlocks, fallthroughExits, null!, entries, exits, dispatcherCode)),
            ("exceptionGroupEntries", () => new(overlaps, boundaries, joins, reachableBlocks, fallthroughExits, dispatchers, null!, exits, dispatcherCode)),
            ("dispatcherExits", () => new(overlaps, boundaries, joins, reachableBlocks, fallthroughExits, dispatchers, entries, null!, dispatcherCode)),
            ("dispatcherCode", () => new(overlaps, boundaries, joins, reachableBlocks, fallthroughExits, dispatchers, entries, exits, null!)),
        };

        foreach (var (parameter, create) in factories)
        {
            var exception = Assert.Throws<ArgumentNullException>(create);
            Assert.Equal(parameter, exception.ParamName);
        }
    }

    [Fact]
    public void ExecuteProjectsAnExceptionGroupWithoutAContinuation()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var group = new StructuredExceptionGroupDraft(0, 1, [], [], []);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet.Create(entry.Index),
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        var exceptionRegion = Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions));
        Assert.Same(group, exceptionRegion.Group);
        Assert.Null(exceptionRegion.FallthroughContinuationIndex);
    }

    [Fact]
    public void ExecuteProjectsAnAllowedFallthroughContinuation()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var continuationBody = new StructuredSequenceDraft([]);
        var group = new StructuredExceptionGroupDraft(
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuationDraft(entry.StartOffset, continuationBody)]);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet.Create(entry.Index),
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Equal(entry.StartOffset, result.NextBlockOffset);
        var exceptionRegion = Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions));
        Assert.Equal(entry.Index, exceptionRegion.FallthroughContinuationIndex);
    }

    // Inside a dispatcher that holds every continuation of a group that needs a dispatcher, the group goes to that
    // dispatcher for them, and is laid out without one of its own, which is never built: one copy per group, however
    // often it is placed.
    [Fact]
    public void ExecuteRoutesAGroupThroughAnEnclosingDispatcherThatHoldsItsContinuations()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var group = PendingGroup(entry);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        state.ActiveDispatchers.Push([entry.Index]);
        var dispatchers = new RecordingContinuationDispatcherBuilder();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor(dispatchers));

        var first = Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(Place(actor, state, entry, out var next)));
        Assert.Null(next);
        var second = Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(Place(actor, state, entry, out _)));

        Assert.NotSame(group, first.Group);
        Assert.Null(first.Group.ContinuationDispatcher);
        Assert.Null(first.Group.PendingContinuationDispatcher);
        Assert.Null(first.Group.ContinuationJoinBlock);
        Assert.Equal(group.NormalContinuations, first.Group.NormalContinuations);
        Assert.Equal([0], first.DispatcherContinuations);
        Assert.Null(first.FallthroughContinuationIndex);
        Assert.Same(first.Group, second.Group);
        Assert.Same(first.Group, state.EnclosedExceptionGroups[group]);
        Assert.Empty(dispatchers.Calls);
        Assert.Empty(state.DispatchedExceptionGroups);
    }

    // A group laid out on its own, outside any dispatcher or inside one that misses one of its continuations, has its
    // dispatcher built from the pending one, by the builder laying it out, and placed after it: once per group,
    // however often it is placed.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExecuteBuildsTheDispatcherOfAGroupLaidOutOnItsOwn(bool insideAnotherDispatcher)
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var group = PendingGroup(entry);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        if (insideAnotherDispatcher) state.ActiveDispatchers.Push([entry.Index + 1]);
        var dispatchers = new RecordingContinuationDispatcherBuilder();
        var builder = new StructuredControlFlowBuilderProbe();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor(dispatchers));

        var first = Place(actor, state, entry, out _, builder);
        var second = Place(actor, state, entry, out _, builder);

        var call = Assert.Single(dispatchers.Calls);
        Assert.Same(builder, call.StructuredControlFlow);
        Assert.Same(group.PendingContinuationDispatcher, call.Pending);
        var placed = Assert.IsType<StructuredExceptionRegionDraft>(first[0]).Group;
        Assert.NotSame(group, placed);
        Assert.Same(call.Result, placed.ContinuationDispatcher);
        Assert.Null(placed.PendingContinuationDispatcher);
        Assert.Equal(entry.Index, placed.ContinuationJoinBlock);
        Assert.Same(call.Result, first[1]);
        Assert.Same(placed, Assert.IsType<StructuredExceptionRegionDraft>(second[0]).Group);
        Assert.Same(placed, state.DispatchedExceptionGroups[group]);
        Assert.Empty(state.EnclosedExceptionGroups);
    }

    // A group whose continuations meet has code for each, the first too, and goes on where they do. Inside a dispatcher that
    // holds every one of them none comes there.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExecuteGoesOnWhereTheContinuationsMeet(bool insideTheirDispatcher)
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        state.ExceptionGroupsByEntry[entry.StartOffset] = PendingGroup(entry) with
        {
            PendingContinuationDispatcher = null,
            ContinuationJoinBlock = entry.Index + 7,
        };
        if (insideTheirDispatcher) state.ActiveDispatchers.Push([entry.Index]);
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var region = Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(Place(actor, state, entry, out var next)));

        Assert.Equal(insideTheirDispatcher ? null : entry.Index + 7, next);
        Assert.Null(region.FallthroughContinuationIndex);
        Assert.Equal(insideTheirDispatcher ? [0] : [], region.DispatcherContinuations);
    }

    // A continuation that starts where the sequence stops has no code in it: what is around the sequence goes on there. Elsewhere
    // outside the sequence's blocks it needs its own.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExecuteGoesOnToItsStopWhenTheContinuationIsThere(bool stopsThere)
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        state.ExceptionGroupsByEntry[entry.StartOffset] = PendingGroup(entry) with { PendingContinuationDispatcher = null };
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();

        var result = CreateExecutor().Execute(new StructuredControlFlowBuilderProbe(), state, entry.StartOffset,
            stopsThere ? entry.Index : entry.Index + 1, ImmutableHashSet<int>.Empty, [], regions);

        Assert.Equal(stopsThere ? entry.Index : null, result.NextBlockOffset);
        Assert.Equal(stopsThere ? 0 : null, Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions)).FallthroughContinuationIndex);
    }

    private static StructuredExceptionGroupDraft PendingGroup(BasicBlock entry) =>
        new(0, 1, [], [], [new StructuredExceptionContinuationDraft(entry.StartOffset, StructuredSequenceDraft.Empty)])
        {
            PendingContinuationDispatcher = new PendingContinuationDispatcher([entry.StartOffset], entry.StartOffset, entry.StartOffset + 1),
        };

    private static ImmutableArray<StructuredRegionDraft> Place(
        IStructuredSequenceStepExecutor actor,
        ControlFlowStructuringState state,
        BasicBlock entry,
        out int? next,
        IStructuredControlFlowBuilder? builder = null)
    {
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var result = actor.Execute(
            builder ?? new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet.Create(entry.Index),
            [],
            regions);
        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        next = result.NextBlockOffset;
        return regions.ToImmutable();
    }

    [Fact]
    public void ExecuteDoesNotProjectADisallowedFallthroughContinuation()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var group = new StructuredExceptionGroupDraft(
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuationDraft(entry.StartOffset, new StructuredSequenceDraft([]))]);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet<int>.Empty,
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        Assert.Null(Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions)).FallthroughContinuationIndex);
    }

    [Fact]
    public void ExecuteDoesNotProjectAFallthroughAlreadyOwnedByTheCurrentPath()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var group = new StructuredExceptionGroupDraft(
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuationDraft(entry.StartOffset, new StructuredSequenceDraft([]))]);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet.Create(entry.Index),
            [entry.Index],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        Assert.Null(Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions)).FallthroughContinuationIndex);
    }

    [Fact]
    public void ExecuteDoesNotProjectAFallthroughOwnedByADispatcher()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var group = new StructuredExceptionGroupDraft(
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuationDraft(entry.StartOffset, new StructuredSequenceDraft([]))]);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        state.DispatchersByNode[entry.Index] = ImmutableHashSet.Create(entry.Index);
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet.Create(entry.Index),
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        Assert.Null(Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions)).FallthroughContinuationIndex);
    }

    // The protected block at 0 goes on to the next block, which a dispatcher holds: the sequence lays that dispatcher out
    // unless it holds the protected block too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExecuteFallsThroughToADispatcherThatStartsAfterTheProtectedBlock(bool holdsProtectedBlock)
    {
        var state = CreateUnconditionalBranchState();
        var entry = state.Graph.Entry;
        var target = state.Graph.GetBlock(Assert.Single(state.Graph.Successors[entry.Index]));
        state.ExceptionGroupsByEntry[entry.Index] = new StructuredExceptionGroupDraft(
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuationDraft(target.StartOffset, new StructuredSequenceDraft([]))]);
        state.DispatchersByNode[target.Index] = holdsProtectedBlock ? [entry.Index, target.Index] : [target.Index];
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.Index,
            null,
            [entry.Index, target.Index],
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Equal(holdsProtectedBlock ? null : target.Index, result.NextBlockOffset);
        Assert.Equal(
            holdsProtectedBlock ? null : 0,
            Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions)).FallthroughContinuationIndex);
    }

    [Fact]
    public void ExecuteRoutesAContinuationThroughTheActiveDispatcher()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var group = new StructuredExceptionGroupDraft(
            0,
            1,
            [],
            [],
            [new StructuredExceptionContinuationDraft(entry.StartOffset, new StructuredSequenceDraft([]))]);
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        state.ActiveDispatchers.Push(ImmutableHashSet.Create(entry.Index));
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet.Create(entry.Index),
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        var exception = Assert.IsType<StructuredExceptionRegionDraft>(Assert.Single(regions));
        Assert.Null(exception.FallthroughContinuationIndex);
        Assert.Equal([0], exception.DispatcherContinuations);
    }

    [Fact]
    public void ExecuteProjectsTheContinuationDispatcherAfterTheExceptionRegion()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry;
        var dispatcher = new StructuredDispatcherDraft(null, [], []);
        var group = new StructuredExceptionGroupDraft(0, 1, [], [], [])
        {
            ContinuationDispatcher = dispatcher,
            ContinuationJoinBlock = entry.Index,
        };
        state.ExceptionGroupsByEntry[entry.StartOffset] = group;
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(CreateExecutor());

        var result = actor.Execute(
            new StructuredControlFlowBuilderProbe(),
            state,
            entry.StartOffset,
            null,
            ImmutableHashSet.Create(entry.Index),
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Equal(entry.StartOffset, result.NextBlockOffset);
        Assert.Collection(
            regions,
            region => Assert.Same(group, Assert.IsType<StructuredExceptionRegionDraft>(region).Group),
            region => Assert.Same(dispatcher, region));
    }

    [Fact]
    public void ExecuteDelegatesANonOverlappingDispatcherWithItsCurrentPath()
    {
        var state = CreateUnconditionalBranchState();
        var entry = state.Graph.Entry;
        var component = ImmutableHashSet.Create(entry.Index);
        state.DispatchersByNode[entry.StartOffset] = component;
        var overlaps = new FixedReachableSetOverlapClassifier(false);
        var boundaries = new RecordingDispatcherBoundaryClipper();
        var joins = new FixedCommonReachableBlockFinder(null);
        var reachableBlocks = new RecordingReachableBlockFinder();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
            new ExceptionRegionSequenceStepExecutor(
                overlaps,
                boundaries,
                joins,
                reachableBlocks,
                new FixedDispatcherFallthroughExitClassifier(false),
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));
        var builder = new StructuredControlFlowBuilderProbe();
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var path = new HashSet<int> { -1 };

        var result = actor.Execute(
            builder,
            state,
            entry.StartOffset,
            null,
            state.Graph.ReachableBlocks,
            path,
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        Assert.Same(builder.DispatcherResult, Assert.Single(regions));
        var call = Assert.Single(builder.DispatcherCalls);
        Assert.Equal(entry.StartOffset, call.Entry);
        Assert.True(call.Component.SetEquals(component));
        Assert.Same(state.Graph.ReachableBlocks, call.Allowed);
        Assert.Null(call.ExitStop);
        Assert.Equal(path, call.Path);
        Assert.NotSame(path, call.Path);
        Assert.Equal(1, boundaries.CallCount);
        Assert.Equal(1, joins.CallCount);
        Assert.Equal(1, overlaps.CallCount);
        Assert.Equal(1, reachableBlocks.CallCount);
    }

    [Fact]
    public void ExecuteEndsADispatcherThatFallsOutOfItsBlocksAtTheSequenceStop()
    {
        var state = CreateUnconditionalBranchState();
        var entry = state.Graph.Entry;
        var component = ImmutableHashSet.Create(entry.Index);
        state.DispatchersByNode[entry.StartOffset] = component;
        var joins = new FixedCommonReachableBlockFinder(entry.Index);
        var fallthroughExits = new FixedDispatcherFallthroughExitClassifier(true);
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
            new ExceptionRegionSequenceStepExecutor(
                new FixedReachableSetOverlapClassifier(false),
                new RecordingDispatcherBoundaryClipper(),
                joins,
                new RecordingReachableBlockFinder(),
                fallthroughExits,
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));
        var builder = new StructuredControlFlowBuilderProbe();
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        const int stop = 1;

        var result = actor.Execute(
            builder,
            state,
            entry.StartOffset,
            stop,
            state.Graph.ReachableBlocks,
            [],
            regions);

        // A dispatcher exit that falls out of the allowed blocks ends the sequence, so
        // no join inside them is sought and the in-region exits run to the stop.
        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Equal(stop, result.NextBlockOffset);
        Assert.Equal(stop, Assert.Single(builder.DispatcherCalls).ExitStop);
        Assert.Equal(0, joins.CallCount);
        var classification = Assert.Single(fallthroughExits.Calls);
        Assert.Same(state, classification.State);
        Assert.True(classification.Dispatcher.SetEquals(component));
        Assert.Same(state.Graph.ReachableBlocks, classification.Allowed);
    }

    [Fact]
    public void ExecuteDelegatesAClosedDispatcherWithoutDiscoveringExitBodies()
    {
        var state = CreateSelfLoopState();
        var entry = state.Graph.Entry;
        state.DispatchersByNode[entry.StartOffset] = ImmutableHashSet.Create(entry.Index);
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var builder = new StructuredControlFlowBuilderProbe();
        var reachableBlocks = new RecordingReachableBlockFinder();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
            new ExceptionRegionSequenceStepExecutor(
                new FixedReachableSetOverlapClassifier(false),
                new RecordingDispatcherBoundaryClipper(),
                new FixedCommonReachableBlockFinder(null),
                reachableBlocks,
                new FixedDispatcherFallthroughExitClassifier(false),
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));

        var result = actor.Execute(
            builder,
            state,
            entry.StartOffset,
            null,
            state.Graph.ReachableBlocks,
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        Assert.Same(builder.DispatcherResult, Assert.Single(regions));
        var call = Assert.Single(builder.DispatcherCalls);
        Assert.Equal(entry.StartOffset, call.Entry);
        Assert.True(call.Component.SetEquals([entry.Index]));
        Assert.Empty(call.Path);
        Assert.Equal(1, builder.CallCount);
        Assert.Equal(0, reachableBlocks.CallCount);
    }

    [Fact]
    public void ExecuteLeavesConditionalBranchPolarityToDispatcherConstruction()
    {
        var branchIfTrue = Execute(CilOperation.BranchIfTrue);
        var branchIfFalse = Execute(CilOperation.BranchIfFalse);

        Assert.True(branchIfTrue.Component.SetEquals(branchIfFalse.Component));
        Assert.Equal(branchIfTrue.Entry, branchIfFalse.Entry);

        static StructuredControlFlowBuilderProbe.DispatcherBuildCall Execute(
            CilOperation operation)
        {
            var state = CreateConditionalBranchState(operation);
            var entry = state.Graph.Entry;
            state.DispatchersByNode[entry.StartOffset] = ImmutableHashSet.Create(entry.Index);
            var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
            var builder = new StructuredControlFlowBuilderProbe();
            var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
                new ExceptionRegionSequenceStepExecutor(
                    new FixedReachableSetOverlapClassifier(false),
                    new RecordingDispatcherBoundaryClipper(),
                    new FixedCommonReachableBlockFinder(null),
                    new RecordingReachableBlockFinder(),
                new FixedDispatcherFallthroughExitClassifier(false),
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));

            var result = actor.Execute(
                builder,
                state,
                entry.StartOffset,
                null,
                state.Graph.ReachableBlocks,
                [],
                regions);

            Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
            Assert.Null(result.NextBlockOffset);
            Assert.Same(builder.DispatcherResult, Assert.Single(regions));
            return Assert.Single(builder.DispatcherCalls);
        }
    }

    [Fact]
    public void ExecuteProjectsDispatcherExitsAndReturnsTheDiscoveredJoin()
    {
        var state = CreateConditionalBranchState(CilOperation.BranchIfTrue);
        var entry = state.Graph.Entry;
        var successors = state.Graph.Successors[entry.Index];
        var join = state.Graph.GetBlock(successors[0]).StartOffset;
        state.DispatchersByNode[entry.StartOffset] = ImmutableHashSet.Create(entry.Index);
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var builder = new StructuredControlFlowBuilderProbe();
        var joins = new FixedCommonReachableBlockFinder(join);
        var reachableBlocks = new RecordingReachableBlockFinder();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
            new ExceptionRegionSequenceStepExecutor(
                new FixedReachableSetOverlapClassifier(false),
                new RecordingDispatcherBoundaryClipper(),
                joins,
                reachableBlocks,
                new FixedDispatcherFallthroughExitClassifier(false),
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));

        var result = actor.Execute(
            builder,
            state,
            entry.StartOffset,
            null,
            state.Graph.ReachableBlocks,
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Equal(join, result.NextBlockOffset);
        Assert.Same(builder.DispatcherResult, Assert.Single(regions));
        var call = Assert.Single(builder.DispatcherCalls);
        Assert.Equal(entry.StartOffset, call.Entry);
        Assert.Equal(join, call.ExitStop);
        Assert.True(call.Component.SetEquals([entry.Index]));
        Assert.Equal(1, builder.CallCount);
        Assert.Equal(1, joins.CallCount);
        Assert.Equal(2, reachableBlocks.CallCount);
    }

    [Fact]
    public void ExecuteBoundsExitBodiesByADiscoveredJoinOutsideTheAllowedRegion()
    {
        var state = CreateConditionalBranchState(CilOperation.BranchIfTrue);
        var entry = state.Graph.Entry;
        var join = state.Graph.GetBlock(state.Graph.Successors[entry.Index][0]).StartOffset;
        state.DispatchersByNode[entry.StartOffset] = ImmutableHashSet.Create(entry.Index);
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var joins = new FixedCommonReachableBlockFinder(join);
        var builder = new StructuredControlFlowBuilderProbe();
        var path = new HashSet<int> { -1 };
        var allowed = ImmutableHashSet.Create(entry.Index);
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
            new ExceptionRegionSequenceStepExecutor(
                new FixedReachableSetOverlapClassifier(false),
                new RecordingDispatcherBoundaryClipper(),
                joins,
                new RecordingReachableBlockFinder(),
                new FixedDispatcherFallthroughExitClassifier(false),
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));

        var result = actor.Execute(
            builder,
            state,
            entry.StartOffset,
            null,
            allowed,
            path,
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Equal(join, result.NextBlockOffset);
        Assert.Same(builder.DispatcherResult, Assert.Single(regions));
        Assert.Equal(1, joins.CallCount);
        var call = Assert.Single(builder.DispatcherCalls);
        Assert.Same(allowed, call.Allowed);
        Assert.Equal(join, call.ExitStop);
        Assert.Equal(path, call.Path);
        Assert.NotSame(path, call.Path);
    }

    [Fact]
    public void ExecuteDelegatesTheReachableFallbackWhenExitReachabilityOverlaps()
    {
        var state = CreateConditionalBranchState(CilOperation.BranchIfTrue);
        var entry = state.Graph.Entry;
        var component = ImmutableHashSet.Create(entry.Index);
        state.DispatchersByNode[entry.StartOffset] = component;
        var regions = ImmutableArray.CreateBuilder<StructuredRegionDraft>();
        var builder = new StructuredControlFlowBuilderProbe();
        var overlaps = new FixedReachableSetOverlapClassifier(true);
        var reachableBlocks = new RecordingReachableBlockFinder();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
            new ExceptionRegionSequenceStepExecutor(
                overlaps,
                new RecordingDispatcherBoundaryClipper(),
                new FixedCommonReachableBlockFinder(null),
                reachableBlocks,
                new FixedDispatcherFallthroughExitClassifier(false),
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));

        var result = actor.Execute(
            builder,
            state,
            entry.StartOffset,
            null,
            state.Graph.ReachableBlocks,
            [],
            regions);

        Assert.Equal(StructuredSequenceStepDisposition.Continue, result.Disposition);
        Assert.Null(result.NextBlockOffset);
        Assert.Same(builder.DispatcherResult, Assert.Single(regions));
        Assert.True(Assert.Single(builder.DispatcherCalls).Component.SetEquals(component));
        Assert.Equal(1, builder.CallCount);
        Assert.Equal(1, overlaps.CallCount);
        Assert.Equal(3, reachableBlocks.CallCount);
    }

    // Exits that meet are followed and laid out to where they meet. Exits that don't go to the sequence's stop, where the
    // sequence around this one goes on, not past it: laid out farther than they were followed, each would hold the rest of the
    // method. The code after the dispatcher starts where its exits end.
    [Theory]
    [InlineData(null, 2, 2)]
    [InlineData(3, 2, 3)]
    [InlineData(null, null, null)]
    public void ExecuteFollowsExitsNoFartherThanTheSequence(int? join, int? stop, int? expected)
    {
        var state = CreateConditionalBranchState(CilOperation.BranchIfTrue);
        var entry = state.Graph.Entry;
        state.DispatchersByNode[entry.StartOffset] = ImmutableHashSet.Create(entry.Index);
        var builder = new StructuredControlFlowBuilderProbe();
        var reachableBlocks = new RecordingReachableBlockFinder();
        var actor = Assert.IsAssignableFrom<IStructuredSequenceStepExecutor>(
            new ExceptionRegionSequenceStepExecutor(
                new FixedReachableSetOverlapClassifier(true),
                new RecordingDispatcherBoundaryClipper(),
                new FixedCommonReachableBlockFinder(join),
                reachableBlocks,
                new FixedDispatcherFallthroughExitClassifier(false),
                new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder()));

        var result = actor.Execute(
            builder,
            state,
            entry.StartOffset,
            stop,
            state.Graph.ReachableBlocks,
            [],
            ImmutableArray.CreateBuilder<StructuredRegionDraft>());

        Assert.Equal([expected, expected, expected], reachableBlocks.Stops);
        Assert.Equal(expected, Assert.Single(builder.DispatcherCalls).ExitStop);
        Assert.Equal(expected, result.NextBlockOffset);
    }

    private static ExceptionRegionSequenceStepExecutor CreateExecutor(IContinuationDispatcherBuilder? dispatchers = null)
    {
        var distances = new ControlFlowDistanceFinder();
        return new ExceptionRegionSequenceStepExecutor(
            new ReachableSetOverlapClassifier(),
            new DispatcherBoundaryClipper(),
            new CommonReachableBlockFinder(
                new ControlFlowPostDominatorFinder(new ControlFlowPostDominanceAnalyzer(new DominatorTreeBuilder())),
                distances),
            new ReachableBlockFinder(distances),
            new DispatcherFallthroughExitClassifier(),
            dispatchers ?? new RecordingContinuationDispatcherBuilder(), new ExceptionGroupEntryFinder(), new DispatcherExitFinder(), new DispatcherCodeFinder());
    }

    private static ControlFlowStructuringState CreateUnconditionalBranchState()
    {
        var body = Body(
            CliValueKind.Void,
            0,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(1)),
            I(1, CilOperation.Return, new CilOperand.None()));
        return new ControlFlowStructuringState(Validate(body));
    }

    private static ControlFlowStructuringState CreateConditionalBranchState(CilOperation operation)
    {
        var body = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, operation, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Return, new CilOperand.None()),
            I(3, CilOperation.Return, new CilOperand.None()));
        return new ControlFlowStructuringState(Validate(body));
    }

    private static ControlFlowStructuringState CreateSelfLoopState()
    {
        var body = Body(
            CliValueKind.Void,
            0,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(0)));
        return new ControlFlowStructuringState(Validate(body));
    }

    private sealed class FixedDispatcherFallthroughExitClassifier(bool result) : IDispatcherFallthroughExitClassifier
    {
        public List<(ControlFlowStructuringState State, ImmutableHashSet<int> Dispatcher, ImmutableHashSet<int> Allowed)> Calls { get; } = [];

        public bool Classify(
            ControlFlowStructuringState state,
            ImmutableHashSet<int> dispatcher,
            ImmutableHashSet<int> allowed)
        {
            Calls.Add((state, dispatcher, allowed));
            return result;
        }
    }

    private sealed class FixedReachableSetOverlapClassifier(bool result) : IReachableSetOverlapClassifier
    {
        public int CallCount { get; private set; }

        public bool Overlaps(ImmutableArray<ImmutableHashSet<int>> reachableSets)
        {
            CallCount++;
            return result;
        }
    }

    private sealed class RecordingDispatcherBoundaryClipper : IDispatcherBoundaryClipper
    {
        public int CallCount { get; private set; }

        public ImmutableHashSet<int> Clip(
            ImmutableHashSet<int> component,
            ImmutableHashSet<int> allowed,
            int? boundary)
        {
            CallCount++;
            return component;
        }
    }

    private sealed class FixedCommonReachableBlockFinder(int? result) : ICommonReachableBlockFinder
    {
        public int CallCount { get; private set; }

        public int? Find(
            ControlFlowStructuringState state,
            int first,
            int second,
            int? stop,
            ImmutableHashSet<int> allowed)
        {
            CallCount++;
            return result;
        }

        public int? Find(
            ControlFlowStructuringState state,
            int[] starts,
            int? stop,
            ImmutableHashSet<int> allowed)
        {
            CallCount++;
            return result;
        }
    }

    private sealed class RecordingReachableBlockFinder : IReachableBlockFinder
    {
        public int CallCount { get; private set; }

        public List<int?> Stops { get; } = [];

        public ImmutableHashSet<int> Find(
            ControlFlowStructuringState state,
            int start,
            int? stop,
            ImmutableHashSet<int> allowed)
        {
            CallCount++;
            Stops.Add(stop);
            return ImmutableHashSet.Create(start);
        }

        public ImmutableHashSet<int> Find(
            ControlFlowGraph graph,
            int entry,
            ImmutableHashSet<int> allowed)
        {
            CallCount++;
            return ImmutableHashSet.Create(entry);
        }

        public ImmutableHashSet<int> Find(
            ControlFlowGraph graph,
            int entry,
            ImmutableHashSet<int> stops,
            ImmutableHashSet<int> allowed)
        {
            CallCount++;
            return ImmutableHashSet.Create(entry);
        }
    }


    private sealed class RecordingContinuationDispatcherBuilder : SynchronousContinuationDispatcherBuilder
    {
        public List<Call> Calls { get; } = [];

        public override ContinuationDispatch Build(
            IStructuredControlFlowBuilder structuredControlFlow,
            ControlFlowStructuringState state,
            PendingContinuationDispatcher pending)
        {
            var result = new StructuredDispatcherDraft(null, [], []);
            Calls.Add(new(structuredControlFlow, pending, result));
            return new(result, state.Graph.Entry.Index);
        }

        public sealed record Call(
            IStructuredControlFlowBuilder StructuredControlFlow,
            PendingContinuationDispatcher Pending,
            StructuredDispatcherDraft Result);
    }

}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using static NetWasm.Compiler.Wasm.Tests.ArrayLoopFixtures;

namespace NetWasm.Compiler.Wasm.Tests;

// Which loops ask for their arrays' held snapshots, and what they read again on entry.
public sealed class ArrayLoopEntrySnapshotPlannerTests
{
    [Fact]
    public void ALoopReadsWhatTheFinderGivesItLocalsFirst()
    {
        var finder = new Finder([Argument, Second, First]);

        var entries = Plan(finder, [Loop(1, 2)], [], [Access(Argument)], [Access(Second), Access(First)]);

        Assert.Equal([First, Second, Argument], entries[new(1)].ToArray());
        var loop = Assert.Single(finder.Loops);
        Assert.Equal(new StructuredBlockId(1), loop.Condition);
        Assert.Equal([1, 2], loop.Blocks.Select(block => block.Value).Order());
        Assert.Equal(3, loop.Slots.Count);
        Assert.Equal([First, Second, Argument], finder.Slots.OrderBy(slot => slot.IsArgument).ThenBy(slot => slot.Index));
    }

    // The slot may hold another array on the loop's later turns. A store to the argument says nothing of the local of its number.
    [Fact]
    public void ALoopDoesNotReadWhatItStores()
    {
        var finder = new Finder([First, Second]);

        Plan(finder, [Loop(1, 2)], [], [Access(First)], [Store(0), Access(Second), StoreArgument(1)]);
        Assert.Equal([Second], Assert.Single(finder.Loops).Slots);
        Plan(finder, [Loop(1, 2)], [], [Access(Argument), Access(First)], [StoreArgument(0)]);
        Assert.Equal([First], Assert.Single(finder.Loops).Slots);
    }

    [Fact]
    public void ALoopThatHoldsNothingReadsNothing() =>
        Assert.Empty(Plan(new Finder([]), [Loop(1, 2)], [], [], [Access(First)]));

    [Fact]
    public void ALoopWithoutAnArrayDoesNotAsk() =>
        Assert.Empty(Asking([Loop(1, 2)], [Access(First)], [], []));

    [Fact]
    public void OnlyTheOutermostLoopAsks()
    {
        var inner = new StructuredSequence([Loop(3, 4)]);

        Assert.Equal([1], Asking([new StructuredLoop(Owner(1), true, inner, StructuredSequence.Empty, StructuredSequence.Empty)],
            [], [], [], [], [Access(First)]));
        Assert.Equal([1], Asking([new StructuredLoop(Owner(1), true, StructuredSequence.Empty, inner, StructuredSequence.Empty)],
            [], [], [], [], [Access(First)]));
        Assert.Empty(Asking([new StructuredLabeledLoop(new(1), inner)], [], [], [], [], [Access(First)]));
    }

    // What follows a loop stands in its exit body, outside it, and a branch's arm repeats nothing.
    [Fact]
    public void ALoopInAnExitBodyOrABranchIsOutermost()
    {
        var inner = new StructuredSequence([Loop(3, 4)]);

        Assert.Equal([3], Asking([new StructuredLoop(Owner(1), true, Code(2), StructuredSequence.Empty, inner)],
            [], [], [], [], [Access(First)]));
        Assert.Equal([3], Asking([new StructuredIf(Owner(1), inner, StructuredSequence.Empty)],
            [], [], [], [], [Access(First)]));
    }

    [Fact]
    public void APostTestLoopAsksByItsConditionAndALoopWithoutOneDoesNot()
    {
        Assert.Equal([1], Asking(
            [new StructuredPostTestLoop(Code(2), Owner(1), true, StructuredSequence.Empty, StructuredSequence.Empty)],
            [], [], [Access(First)]));
        Assert.Empty(Asking([new StructuredLoop(null, true, Code(2), StructuredSequence.Empty, StructuredSequence.Empty)],
            [], [], [Access(First)]));
    }

    [Fact]
    public void NoCachedArrayPlansNothing()
    {
        var finder = new Finder([First]);

        Assert.Empty(new ArrayLoopEntrySnapshotPlanner(finder)
            .Plan(Method([Loop(1, 2)], ([1], []), ([2, 3], []), ([1], []), ([], [])), ArrayMetadataCachingPlan.Empty));
        Assert.Empty(finder.Loops);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var planner = new ArrayLoopEntrySnapshotPlanner(new Finder([]));

        Assert.Throws<ArgumentNullException>(() => new ArrayLoopEntrySnapshotPlanner(null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, ArrayMetadataCachingPlan.Empty));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Method([], ([], [])), null!));
    }

    // The condition blocks of the loops the planner asks for.
    private static IEnumerable<int> Asking(StructuredRegion[] regions, params CilInstruction[][] blocks)
    {
        var finder = new Finder([First]);
        var entries = Plan(finder, regions, blocks);
        Assert.Equal(entries.Keys.Order(Comparer<StructuredBlockId>.Create((x, y) => x.Value - y.Value)),
            finder.Loops.Select(loop => loop.Condition));
        return finder.Loops.Select(loop => loop.Condition.Value);
    }

    private static ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> Plan(
        Finder finder, StructuredRegion[] regions, params CilInstruction[][] blocks)
    {
        var method = Method(regions, [.. blocks.Select(block => (Array.Empty<int>(), block))]);
        return new ArrayLoopEntrySnapshotPlanner(finder).Plan(method, Arrays(method));
    }

    private sealed class Finder(ImmutableHashSet<ArrayReferenceSlot> held) : IHeldArraySnapshotFinder
    {
        public ImmutableArray<ArrayReadingLoop> Loops { get; private set; } = [];

        public ImmutableHashSet<ArrayReferenceSlot> Slots { get; private set; } = [];

        public ImmutableArray<ImmutableHashSet<ArrayReferenceSlot>> Find(
            StructuredMethod method, ImmutableHashSet<ArrayReferenceSlot> slots, ImmutableArray<ArrayReadingLoop> loops)
        {
            (Loops, Slots) = (loops, slots);
            return [.. loops.Select(_ => held)];
        }
    }
}

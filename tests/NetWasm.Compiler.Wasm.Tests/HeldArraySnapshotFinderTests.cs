// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using static NetWasm.Compiler.Wasm.Tests.ArrayLoopFixtures;

namespace NetWasm.Compiler.Wasm.Tests;

// Which arrays' snapshots a call has left behind on the way into a loop. Block 1 is the loop's condition and block 2 its
// body unless a test says otherwise; the loop accesses First.
public sealed class HeldArraySnapshotFinderTests
{
    private static readonly ArrayReadingLoop Reading = new(new(1), [new(1), new(2)], [First]);

    [Fact]
    public void ACallAfterTheStoreHoldsTheSnapshot() =>
        Assert.Equal([First], Find(([1], [Store(0), Call()]), ([2, 3], []), ([1], []), ([], [])));

    [Fact]
    public void AStoreAfterTheLastCallTakesANewOne()
    {
        Assert.Empty(Find(([1], [Store(0), Call(), Store(0)]), ([2, 3], []), ([1], []), ([], [])));
        Assert.Empty(Find([Reading with { Slots = [Argument] }],
            ([1], [Call(), StoreArgument(0)]), ([2, 3], []), ([1], []), ([], []))[0]);
    }

    [Fact]
    public void NoCallOnTheWayHoldsNothing() =>
        Assert.Empty(Find(([1], [Store(0)]), ([2, 3], []), ([1], []), ([], [])));

    // Block 3 calls and returns; only block 0 goes on to the loop.
    [Fact]
    public void ACallOnAPathThatDoesNotReachTheLoopHoldsNothing() =>
        Assert.Empty(Find(([3, 1], [Store(0)]), ([2, 4], []), ([1], []), ([], [Call()]), ([], [])));

    [Fact]
    public void ACallOnOneOfTwoPathsIntoTheLoopHoldsTheSnapshot() =>
        Assert.Equal([First], Find(([3, 1], [Store(0)]), ([2, 4], []), ([1], []), ([1], [Call()]), ([], [])));

    // Block 3 calls and block 4 does not; both go to block 5 and on to the loop.
    [Fact]
    public void ACallOnOneOfTwoPathsThatMeetBeforeTheLoopHoldsTheSnapshot() =>
        Assert.Equal([First], Find(
            ([3, 4], [Store(0)]), ([2, 6], []), ([1], []), ([5], [Call()]), ([5], []), ([1], []), ([], [])));

    // Block 3, between the call and the loop, stores the array.
    [Fact]
    public void AStoreInALaterBlockThanTheCallTakesANewOne() =>
        Assert.Empty(Find(([3], [Store(0), Call()]), ([2, 4], []), ([1], []), ([1], [Store(0)]), ([], [])));

    // A call in the loop is behind its entry, and one after it is ahead.
    [Fact]
    public void ACallInTheLoopOrAfterItHoldsNothingForIt() =>
        Assert.Empty(Find(([1], [Store(0)]), ([2, 3], [Call()]), ([1], [Call()]), ([], [Call()])));

    [Fact]
    public void AStoreOfAnotherArrayLeavesThisOneHeld() =>
        Assert.Equal([First], Find(([1], [Store(0), Call(), Store(1)]), ([2, 3], []), ([1], []), ([], [])));

    // The loops 1-2 and 3-4 follow each other. The first one's entry reads the array again.
    [Fact]
    public void ALoopsEntryServesTheLoopsAfterIt()
    {
        ImmutableArray<ArrayReadingLoop> loops = [Reading, new(new(3), [new(3), new(4)], [First, Second])];

        var once = Find(loops, ([1], [Store(0), Store(1), Call()]), ([2, 3], []), ([1], []), ([4, 5], []), ([3], []), ([], []));
        var again = Find(loops, ([1], [Store(0), Store(1), Call()]), ([2, 3], []), ([1], [Call()]), ([4, 5], []), ([3], []), ([], []));

        Assert.Equal([First], once[0]);
        Assert.Equal([Second], once[1]);
        Assert.Equal([First], again[0]);
        Assert.Equal([First, Second], again[1].OrderBy(slot => slot.Index));
    }

    // Blocks 3 and 4 are a loop without arrays around the way to the loop: the call at its end reaches the loop too.
    [Fact]
    public void ACallReachesTheLoopAroundAnotherOne() =>
        Assert.Equal([First], Find(([3], [Store(0)]), ([2, 5], []), ([1], []), ([4, 1], []), ([3], [Call()]), ([], [])));

    [Fact]
    public void OnlyWhatTheClassifierCallsCounts()
    {
        var method = Method([Loop(1, 2)], ([1], [Store(0), Call()]), ([2, 3], []), ([1], []), ([], []));

        Assert.Empty(new HeldArraySnapshotFinder(new NothingCalls()).Find(method, [First, Second, Argument], [Reading])[0]);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var finder = new HeldArraySnapshotFinder(CallingInstructionClassifier.Instance);

        Assert.Throws<ArgumentNullException>(() => new HeldArraySnapshotFinder(null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method([], ([], [])), null!, []));
    }

    private static ImmutableHashSet<ArrayReferenceSlot> Find(params (int[] Next, CilInstruction[] Instructions)[] blocks) =>
        Find([Reading], blocks)[0];

    private static ImmutableArray<ImmutableHashSet<ArrayReferenceSlot>> Find(
        ImmutableArray<ArrayReadingLoop> loops, params (int[] Next, CilInstruction[] Instructions)[] blocks) =>
        new HeldArraySnapshotFinder(CallingInstructionClassifier.Instance)
            .Find(Method([], blocks), [First, Second, Argument], loops);

    private sealed class NothingCalls : ICallingInstructionClassifier
    {
        public bool Calls(CilInstruction instruction) => false;
    }
}

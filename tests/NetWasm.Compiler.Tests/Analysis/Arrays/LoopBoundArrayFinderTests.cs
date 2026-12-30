// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

public sealed class LoopBoundArrayFinderTests
{
    private const int Length = 5;

    internal static ILoopBoundArrayFinder Arrays() => new LoopBoundArrayFinder(
        new HeldSlotsReader(new StackValueOriginAnalysis(), new StoredSlotReader(new SlotAccessReader()), new AddressTakenVariableFinder()),
        new ArrayLengthLocalFinder(new HeldSlotResolver()));

    // The local the array is in, where the guard compares with its length read on the way: in the entry, or in the guard's own
    // block; not in the loop's body, which the guard is reached without. An argument is in no local.
    [Theory]
    [InlineData(false, 0, 7)]
    [InlineData(false, 7, -1)]
    [InlineData(true, 0, -1)]
    public void ALengthReadOnTheWayToTheGuardNamesItsArray(bool isArgument, int read, int found)
    {
        var (flow, loop) = Loop();

        Assert.Equal([found], new LoopBoundArrayFinder(new BlocksOnly(), new Lengths((isArgument, 7), read))
            .Find(flow, [loop with { ArrayLocal = -1, LengthLocal = Length }], Dominators(flow)));
    }

    // A loop bounded by an array's own length keeps that array, beside one bounded by a local, and by a local nothing is known of.
    [Fact]
    public void EachLoopKeepsTheArrayItsGuardReads()
    {
        var (flow, loop) = Loop();

        Assert.Equal([loop.ArrayLocal, 7, -1], new LoopBoundArrayFinder(new BlocksOnly(), new Lengths((false, 7), 0)).Find(flow,
            [loop, loop with { ArrayLocal = -1, LengthLocal = Length }, loop with { ArrayLocal = -1, LengthLocal = Length + 1 }], Dominators(flow)));
    }

    [Fact]
    public void NothingIsReadWhereNoLoopIsBoundedByALocal()
    {
        var (flow, loop) = Loop();

        Assert.Equal([loop.ArrayLocal], new LoopBoundArrayFinder(new Unread(), new Lengths((false, 7), 0)).Find(flow, [loop], Dominators(flow)));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (flow, loop) = Loop();
        var lengths = new Lengths((false, 7), 0);

        Assert.Throws<ArgumentNullException>(() => new LoopBoundArrayFinder(null!, lengths));
        Assert.Throws<ArgumentNullException>(() => new LoopBoundArrayFinder(new BlocksOnly(), null!));
        Assert.Throws<ArgumentNullException>(() => Arrays().Find(null!, [loop], Dominators(flow)));
        Assert.Throws<ArgumentNullException>(() => Arrays().Find(flow, [loop], null!));
    }

    private static (ValidatedControlFlowGraph Flow, ArrayLoopInduction Loop) Loop()
    {
        var fixture = ArrayLoopInductionAnalyzerTests.Create(0, 1);
        return (fixture.Flow, Assert.Single(fixture.Analyzer.Analyze(fixture.Flow)));
    }

    private static DominatorTree Dominators(ValidatedControlFlowGraph flow) => new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())
        .Analyze(flow.Graph, flow.Graph.Entry.Index, flow.Graph.ReachableBlocks);

    // The local holds the array's length, read at the instruction.
    private sealed class Lengths((bool IsArgument, int Index) array, int read) : IArrayLengthLocalFinder
    {
        public IReadOnlyDictionary<int, ArrayLengthLocal> Find(ValidatedControlFlowGraph controlFlow, HeldSlots slots, DominatorTree dominators) =>
            new Dictionary<int, ArrayLengthLocal> { [Length] = new(array, read) };
    }

    // The block of each instruction.
    private sealed class BlocksOnly : IHeldSlotsReader
    {
        public HeldSlots Read(ValidatedControlFlowGraph controlFlow) => new(controlFlow.Graph.MethodBody.Instructions, null!,
            [.. controlFlow.Graph.MethodBody.Instructions.Select(instruction => controlFlow.Graph.Blocks.Single(block => block.Instructions.Contains(instruction)).Index)],
            new Dictionary<(bool IsArgument, int Index), ImmutableArray<int>>(), ImmutableHashSet<(bool IsArgument, int Index)>.Empty);
    }

    private sealed class Unread : IHeldSlotsReader
    {
        public HeldSlots Read(ValidatedControlFlowGraph controlFlow) => throw new InvalidOperationException("Read for a loop bounded by an array.");
    }
}

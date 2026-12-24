// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// The bounds that hold where each reached block starts, on every path to it.
public sealed class ArrayIndexBoundSolverTests
{
    private static readonly Slot Array = (true, 0);
    private static readonly Slot IndexSlot = (true, 1);

    // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 10 (the guard); 5 nop; 6 nop; 7 ldarg.2; 8 brtrue 5; 9 nop; 10 ret
    private static ValidatedControlFlowGraph Loop() => Flow(
    [
        Op(CilOperation.LoadArgument, Idx(1)), Op(CilOperation.LoadArgument, Idx(0)), Op(CilOperation.LoadArrayLength),
        Op(CilOperation.ConvertInt32), Op(CilOperation.BranchIfGreaterThanOrEqualUnsigned, Tgt(10)), Op(CilOperation.Nop),
        Op(CilOperation.Nop), Op(CilOperation.LoadArgument, Idx(2)), Op(CilOperation.BranchIfTrue, Tgt(5)),
        Op(CilOperation.Nop), Op(CilOperation.Return),
    ]);

    // A bound holds around a loop whose body stores neither slot; where the body stores the index, not even at its head.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ABoundIsKeptAroundALoopOnlyWhileItsSlotsAreNotStored(bool storedInLoop, bool holds)
    {
        var flow = Loop();
        var stores = storedInLoop ? new Dictionary<int, Slot> { [6] = IndexSlot } : [];

        var entries = Solve(flow, stores, Guard(flow, 4, 5));

        Assert.Equal(holds, entries[BlockAt(flow, 5)].Contains(ArgumentBound));
        Assert.Equal(holds, entries[BlockAt(flow, 9)].Contains(ArgumentBound));
        Assert.Empty(entries[BlockAt(flow, 10)]);
        Assert.Empty(entries[BlockAt(flow, 0)]);
    }

    // A store of the array ends the bound as one of the index does.
    [Fact]
    public void AStoreOfTheArrayEndsTheBoundToo()
    {
        var flow = Loop();

        var entries = Solve(flow, new Dictionary<int, Slot> { [6] = Array }, Guard(flow, 4, 5));

        Assert.Empty(entries[BlockAt(flow, 5)]);
    }

    [Fact]
    public void AStoreOfAnotherSlotKeepsTheBound()
    {
        var flow = Loop();

        var entries = Solve(flow, new Dictionary<int, Slot> { [6] = (false, 3) }, Guard(flow, 4, 5));

        Assert.Contains(ArgumentBound, entries[BlockAt(flow, 5)]);
    }

    [Fact]
    public void WithNoGuardNoBoundHolds()
    {
        var flow = Loop();

        var entries = Solve(flow, [], []);

        Assert.All(entries.Values, Assert.Empty);
        Assert.Equal(flow.Graph.ReachableBlocks.Order(), entries.Keys.Order());
    }

    // 0 ldarg.2; 1 brtrue 5; 2 ldarg.2; 3 brtrue 5 (the guard, on the edge it takes); 4 nop; 5 ret
    [Fact]
    public void ABoundDoesNotHoldWhereAnotherPathJoinsWithout()
    {
        var flow = Flow(
        [
            Op(CilOperation.LoadArgument, Idx(2)), Op(CilOperation.BranchIfTrue, Tgt(5)), Op(CilOperation.LoadArgument, Idx(2)),
            Op(CilOperation.BranchIfTrue, Tgt(5)), Op(CilOperation.Nop), Op(CilOperation.Return),
        ]);

        var entries = Solve(flow, [], Guard(flow, 3, 5));

        Assert.Empty(entries[BlockAt(flow, 5)]);
    }

    // The method's first block begins with no bound, even where a branch returns to it.
    [Fact]
    public void TheEntryBeginsWithNoBound()
    {
        // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 blt.un 0 (the guard, taken back to the entry); 5 ret
        var flow = Flow(
        [
            Op(CilOperation.LoadArgument, Idx(1)), Op(CilOperation.LoadArgument, Idx(0)), Op(CilOperation.LoadArrayLength),
            Op(CilOperation.ConvertInt32), Op(CilOperation.BranchIfLessThanUnsigned, Tgt(0)), Op(CilOperation.Return),
        ]);

        var entries = Solve(flow, [], Guard(flow, 4, 0));

        Assert.Empty(entries[BlockAt(flow, 0)]);
    }

    // A block no path from the entry reaches is not solved, and its edges bound nothing.
    [Fact]
    public void ABlockNothingReachesIsLeftOut()
    {
        // 0 br 2; 1 nop; 2 ret
        var flow = Flow([Op(CilOperation.Branch, Tgt(2)), Op(CilOperation.Nop), Op(CilOperation.Return)]);

        var entries = Solve(flow, [], []);

        Assert.Equal([BlockAt(flow, 0), BlockAt(flow, 2)], entries.Keys.Order());
        Assert.Empty(entries[BlockAt(flow, 2)]);
    }

    // Control enters a finally from wherever its protected block leaves, so it starts with no bound, and a leave's target
    // is entered from the finally's end too: a finally that stores the index ends the bound.
    [Fact]
    public void ABoundDoesNotReachIntoAFinallyOrPastIt()
    {
        // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 11 (the guard); try { 5 leave 9 } finally { 6 ldarg.2; 7 starg.1;
        // 8 endfinally } 9 nop; 10 nop; 11 ret
        var flow = Flow(
        [
            Op(CilOperation.LoadArgument, Idx(1)), Op(CilOperation.LoadArgument, Idx(0)), Op(CilOperation.LoadArrayLength),
            Op(CilOperation.ConvertInt32), Op(CilOperation.BranchIfGreaterThanOrEqualUnsigned, Tgt(11)),
            Op(CilOperation.Leave, Tgt(9)), Op(CilOperation.LoadArgument, Idx(2)), Op(CilOperation.StoreArgument, Idx(1)),
            Op(CilOperation.EndFinally), Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Return),
        ], [new CilExceptionRegion(CilExceptionRegionKind.Finally, 5, 1, 6, 3, null, null)]);

        var entries = Solve(flow, new Dictionary<int, Slot> { [7] = IndexSlot }, Guard(flow, 4, 5));

        Assert.Contains(ArgumentBound, entries[BlockAt(flow, 5)]);
        Assert.Empty(entries[BlockAt(flow, 6)]);
        Assert.Empty(entries[BlockAt(flow, 9)]);
    }

    // Control enters a filter, and its handler, from wherever the protected block throws.
    [Fact]
    public void ABoundDoesNotReachIntoAFilterOrItsHandler()
    {
        // 0 ldarg.1; 1 ldarg.0; 2 ldlen; 3 conv.i4; 4 bge.un 13 (the guard); try { 5 leave 13 } filter { 6 pop; 7 ldc.i4 1;
        // 8 endfilter } handler { 9 pop; 10 nop; 11 leave 13 } 12 nop; 13 ret
        var flow = Flow(
        [
            Op(CilOperation.LoadArgument, Idx(1)), Op(CilOperation.LoadArgument, Idx(0)), Op(CilOperation.LoadArrayLength),
            Op(CilOperation.ConvertInt32), Op(CilOperation.BranchIfGreaterThanOrEqualUnsigned, Tgt(13)),
            Op(CilOperation.Leave, Tgt(13)), Op(CilOperation.Pop), Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Op(CilOperation.EndFilter), Op(CilOperation.Pop), Op(CilOperation.Nop), Op(CilOperation.Leave, Tgt(13)),
            Op(CilOperation.Nop), Op(CilOperation.Return),
        ], [new CilExceptionRegion(CilExceptionRegionKind.Filter, 5, 1, 9, 3, null, 6)]);

        var entries = Solve(flow, [], Guard(flow, 4, 5));

        Assert.Contains(ArgumentBound, entries[BlockAt(flow, 5)]);
        Assert.Empty(entries[BlockAt(flow, 6)]);
        Assert.Empty(entries[BlockAt(flow, 9)]);
    }

    // A filter's first block starts with no bound even when a branch within the filter also enters it.
    [Fact]
    public void AFilterThatBranchesBackToItsStartStillStartsWithNoBound()
    {
        // try { 0 leave 13 } filter { 1 ldarg.1; 2 ldarg.0; 3 ldlen; 4 conv.i4; 5 bge.un 1 (the guard, taken to the start);
        // 6 nop; 7 pop; 8 ldc.i4 1; 9 endfilter } handler { 10 pop; 11 leave 13 } 12 nop; 13 ret
        var flow = Flow(
        [
            Op(CilOperation.Leave, Tgt(13)), Op(CilOperation.LoadArgument, Idx(1)), Op(CilOperation.LoadArgument, Idx(0)),
            Op(CilOperation.LoadArrayLength), Op(CilOperation.ConvertInt32),
            Op(CilOperation.BranchIfGreaterThanOrEqualUnsigned, Tgt(1)), Op(CilOperation.Nop), Op(CilOperation.Pop),
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Op(CilOperation.EndFilter), Op(CilOperation.Pop),
            Op(CilOperation.Leave, Tgt(13)), Op(CilOperation.Nop), Op(CilOperation.Return),
        ], [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 1, 10, 2, null, 1)]);

        var entries = Solve(flow, [], Guard(flow, 5, 1));

        Assert.Empty(entries[BlockAt(flow, 1)]);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var flow = Loop();
        var solver = new ArrayIndexBoundSolver(new OffsetStores(new Dictionary<int, Slot>()));

        Assert.Throws<ArgumentNullException>(() => new ArrayIndexBoundSolver(null!));
        Assert.Throws<ArgumentNullException>(() => solver.Solve(null!, new Dictionary<int, ArrayIndexGuard>()));
        Assert.Throws<ArgumentNullException>(() => solver.Solve(flow.Graph, null!));
    }

    // The guard of the block ending at the given offset, bounding the index along its edge to the block at another.
    private static Dictionary<int, ArrayIndexGuard> Guard(ValidatedControlFlowGraph flow, int branchOffset, int successorOffset) =>
        new() { [BlockAt(flow, branchOffset)] = new ArrayIndexGuard(BlockAt(flow, successorOffset), ArgumentBound) };

    private static IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Solve(
        ValidatedControlFlowGraph flow, Dictionary<int, Slot> stores, Dictionary<int, ArrayIndexGuard> guards) =>
        new ArrayIndexBoundSolver(new OffsetStores(stores)).Solve(flow.Graph, guards);
}

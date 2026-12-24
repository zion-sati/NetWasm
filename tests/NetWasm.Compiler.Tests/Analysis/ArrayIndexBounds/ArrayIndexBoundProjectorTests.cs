// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// The bounds that hold where given instructions start: the block's, less those on a slot once the block has stored it.
public sealed class ArrayIndexBoundProjectorTests
{
    // 0 nop; 1 nop (stores in these tests); 2 nop; 3 ret
    private readonly ValidatedControlFlowGraph _flow = Flow(
        [Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Return)]);

    // A store ends a bound from the next instruction on, not at the store itself.
    [Theory]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, false)]
    [InlineData(true, 5, true)]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, true)]
    public void AStoreOfASlotTheBoundNamesEndsItFromTheNextInstruction(bool isArgument, int index, bool kept)
    {
        var bounds = Project(new Dictionary<int, Slot> { [1] = (isArgument, index) }, entry: [ArgumentBound], 0, 1, 2, 3);

        Assert.Equal([ArgumentBound], bounds[0]);
        Assert.Equal([ArgumentBound], bounds[1]);
        Assert.Equal(kept ? [ArgumentBound] : [], bounds[2]);
        Assert.Equal(kept ? [ArgumentBound] : [], bounds[3]);
    }

    [Fact]
    public void AStoreWhereNoBoundHoldsChangesNothing()
    {
        var bounds = Project(new Dictionary<int, Slot> { [1] = (true, 0) }, entry: [], 0, 1, 2, 3);

        Assert.All(bounds.Values, Assert.Empty);
        Assert.Equal([0, 1, 2, 3], bounds.Keys.Order());
    }

    [Fact]
    public void OnlyTheAskedInstructionsAreAnswered()
    {
        var bounds = Project([], entry: [ArgumentBound], 2);

        Assert.Equal(2, Assert.Single(bounds.Keys));
        Assert.Equal([ArgumentBound], bounds[2]);
    }

    [Fact]
    public void ABlockTheSolutionHasNothingForHoldsNoBound()
    {
        var bounds = new ArrayIndexBoundProjector(new OffsetStores(new Dictionary<int, Slot>()))
            .Project([Block(_flow, 0)], new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>(), new HashSet<int> { 1 });

        Assert.Empty(bounds[1]);
    }

    [Fact]
    public void AnInstructionOutsideTheReachedBlocksIsNotAnswered()
    {
        var bounds = new ArrayIndexBoundProjector(new OffsetStores(new Dictionary<int, Slot>()))
            .Project([], new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>(), new HashSet<int> { 1 });

        Assert.Empty(bounds);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var projector = new ArrayIndexBoundProjector(new OffsetStores(new Dictionary<int, Slot>()));
        var entries = new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();

        Assert.Throws<ArgumentNullException>(() => new ArrayIndexBoundProjector(null!));
        Assert.Throws<ArgumentNullException>(() => projector.Project(null!, entries, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => projector.Project([], null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => projector.Project([], entries, null!));
    }

    private IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Project(
        Dictionary<int, Slot> stores, ImmutableHashSet<ArrayIndexBound> entry, params int[] offsets) =>
        new ArrayIndexBoundProjector(new OffsetStores(stores)).Project(
            [Block(_flow, 0)],
            new Dictionary<int, ImmutableHashSet<ArrayIndexBound>> { [BlockAt(_flow, 0)] = entry },
            offsets.ToHashSet());
}

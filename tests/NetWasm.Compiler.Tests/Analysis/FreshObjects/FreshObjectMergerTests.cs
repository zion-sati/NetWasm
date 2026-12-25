// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshObjectMergerTests
{
    private readonly FreshObjectMerger _merger = new(new FreshObjectDropper());

    // Either way around.
    private void Merges(string expected, FreshObjectState left, FreshObjectState right)
    {
        Assert.Equal(expected, _merger.Merge(left, right).Text());
        Assert.Equal(expected, _merger.Merge(right, left).Text());
    }

    private static FreshObjectState Known() => State(Object(1), Zero).In(1, (false, 0)).With(1, (FirstKey, Zero), (LinkKey, Null));

    [Fact]
    public void TheSameStaysAndIsTheFirstState()
    {
        var left = Known();

        Assert.Same(left, _merger.Merge(left, left));
        Assert.Same(left, _merger.Merge(left, Known()));
        // A value already not known takes nothing.
        var unknown = State().With(1, (FirstKey, null));
        Assert.Same(unknown, _merger.Merge(unknown, State().With(1, (FirstKey, Zero))));
        Assert.Same(FreshObjectState.Empty, _merger.Merge(FreshObjectState.Empty, Known()));
    }

    [Fact]
    public void AFieldOneSideStoredToIsNotKnown()
    {
        Merges("l0=o1 o1{1:?,2:0}", State().In(1, (false, 0)).With(1, (FirstKey, Zero), (SecondKey, Zero)),
            State().In(1, (false, 0)).With(1, (FirstKey, Number(5)), (SecondKey, Zero)));
        // The default on one side.
        Merges("o1{1:?}", State().With(1), State().With(1, (FirstKey, Number(5))));
    }

    [Fact]
    public void ASlotTheSidesDisagreeOnMayHoldEithersObject()
    {
        Merges("l0=o1 l1=o2 o1{} o2{}", State().In(1, (false, 0)).In(2, (false, 1)).With(1).With(2),
            State().In(1, (false, 0)).In(2, (false, 1)).With(1).With(2));
        Merges("l0=o1 l1=o2 l2?o1 l2?o2 o1{} o2{}", State().In(1, (false, 0), (false, 2)).In(2, (false, 1)).With(1).With(2),
            State().In(1, (false, 0)).In(2, (false, 1), (false, 2)).With(1).With(2));
        // A slot only one side has it in.
        Merges("l0?o1 o1{}", State().In(1, (false, 0)).With(1), State().With(1));
    }

    [Fact]
    public void ASlotThatMayHoldAnObjectOnOneSideStillMay()
    {
        Merges("l0?o1 l1?o1 o1{}", State().MaybeIn(1, (false, 0)).With(1), State().MaybeIn(1, (false, 1)).With(1));
        Merges("l0?o1 l0?o2 o1{} o2{}", State().MaybeIn(1, (false, 0)).With(1).With(2), State().In(2, (false, 0)).With(1).With(2));
        // An object that goes takes its slots with it.
        Merges("? l0?o2 o2{}", State(Object(1)).MaybeIn(1, (false, 1)).MaybeIn(2, (false, 0)).With(1).With(2), State(Zero).With(1).With(2));
        // Nothing the first side did not know.
        var left = State().MaybeIn(1, (false, 0)).With(1);
        Assert.Same(left, _merger.Merge(left, State().In(1, (false, 0)).With(1)));
    }

    [Fact]
    public void TheFirstObjectGoesOnceMoreSlotsMayHoldObjectsThanAStateKeeps()
    {
        var slots = Enumerable.Range(1, FreshObjectMerger.MaximumPossibleSlots - 1).Select(static index => (false, index)).ToArray();
        var left = State().MaybeIn(1, slots).With(1).With(2);

        Assert.Equal(FreshObjectMerger.MaximumPossibleSlots, _merger.Merge(left, State().In(2, (true, 0)).With(1).With(2)).PossibleSlots.Count);
        Merges("a0?o2 a1?o2 o2{}", left, State().In(2, (true, 0), (true, 1)).With(1).With(2));
    }

    [Fact]
    public void AnObjectAStackPlaceMayHoldGoes()
    {
        Merges("? 0", State(Object(1), Zero).With(1).With(2), State(Object(2), Zero).With(1).With(2));
        Merges("?", State(Object(1)).With(1), State(Zero).With(1));
        Merges("?", State(Zero), State(Number(1)));
        // Below what the other side knows.
        Merges("0", State(Object(1), Zero).With(1), State(Zero).With(1));
    }

    [Fact]
    public void AnObjectAFieldMayHoldGoes()
    {
        Merges("o1{3:?}", State().With(1, (LinkKey, Object(2))).With(2), State().With(1, (LinkKey, Null)).With(2));
        // The default on the other side.
        Merges("o1{3:?}", State().With(1, (LinkKey, Object(2))).With(2), State().With(1).With(2));
    }

    // One side never made it, so its slots may hold an older one; what it held goes with it.
    [Fact]
    public void AnObjectOnlyOneSideKnowsGoes() =>
        Merges("o3{}", State().In(1, (false, 0)).With(1, (LinkKey, Object(2))).With(2).With(3), State().With(2).With(3));

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new FreshObjectMerger(null!));
        Assert.Throws<ArgumentNullException>(() => _merger.Merge(null!, FreshObjectState.Empty));
        Assert.Throws<ArgumentNullException>(() => _merger.Merge(FreshObjectState.Empty, null!));
    }
}

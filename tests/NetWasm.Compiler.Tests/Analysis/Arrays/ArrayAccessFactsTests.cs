// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;
using Slot = (bool IsArgument, int Index);

// The planner's state: a block starts with nothing checked; a store to a slot forgets what the block checked through
// it; a dereference proves a reference the block checked and leaves a stable slot's for the dominance pass.
public sealed class ArrayAccessFactsTests
{
    [Fact]
    public void ABlockStartsWithNothingCheckedAndKeepsWhatTheMethodProved()
    {
        var facts = Filled();

        facts.StartBlock();

        Assert.Equal("checked=1 nonnull=2 dims=3:1 unproven=0:5:a0 accessed=a0@0 unprovenpairs=0:6:a0[a1] pairblocks=a0[a1]@0",
            Describe(facts));
    }

    // A store to a slot forgets the references, pairs, dimensions and rows of it or indexed by it; the rest stay.
    [Theory]
    [InlineData(true, 1, "refs=a0 pairs=a0[#2] blockdims=a0.0[#2] rows=a0[#2] rowpairs=a0[#2][#2]")]
    [InlineData(true, 0, "refs=a1")]
    [InlineData(false, 0, "refs=a0,a1 pairs=a0[#2],a0[a1],a1[a0] blockdims=a0.0[#2],a0.0[a1],a1.0[a0] rows=a0[#2],a0[a1],a1[a0] rowpairs=a0[#2][#2],a0[a1][a1],a1[a0][a0]")]
    public void AStoreForgetsWhatTheBlockCheckedThroughItsSlot(bool argument, int index, string left)
    {
        var facts = Facts();
        (Slot Array, ArrayAccessOrigin Index)[] pairs = [(Arg(0), From(Arg(1))), (Arg(0), Constant(2)), (Arg(1), From(Arg(0)))];
        foreach (var (array, at) in pairs)
        {
            facts.CheckedReferences.Add(array);
            facts.CheckedPairs.Add((array, at));
            facts.CheckedDimensions.Add((array, 0, at));
            facts.CheckedRows.Add(Row(array, at));
            facts.CheckedRowPairs.Add((Row(array, at), at));
        }

        facts.Forget((argument, index));

        Assert.Equal(left, Describe(facts));
    }

    [Fact]
    public void ForgettingRowsKeepsEverythingElse()
    {
        var facts = Filled();

        facts.ForgetRows();

        Assert.Equal("checked=1 nonnull=2 dims=3:1 refs=a0 pairs=a0[a1] blockdims=a0.0[a1] unproven=0:5:a0 accessed=a0@0 " +
            "unprovenpairs=0:6:a0[a1] pairblocks=a0[a1]@0", Describe(facts));
    }

    // A reference the block checked is proven; a stable slot's is left for the dominance pass, and its block noted
    // either way; any other's proves nothing.
    [Theory]
    [InlineData(true, false, "nonnull=7 refs=a0")]
    [InlineData(true, true, "nonnull=7 refs=a0 accessed=a0@3")]
    [InlineData(false, true, "unproven=3:7:a0 accessed=a0@3")]
    [InlineData(false, false, "")]
    public void ADereferenceIsProvenHereOrLeftForTheDominancePass(bool checkedHere, bool stable, string facts)
    {
        var state = Facts(stable: stable ? [Arg(0)] : []);
        if (checkedHere) state.CheckedReferences.Add(Arg(0));

        state.Dereference(Arg(0), 7, 3);

        Assert.Equal(facts, Describe(state));
    }

    [Fact]
    public void ThePlanHoldsTheProvenAccessesNonNullChecksAndDimensions()
    {
        var plan = Filled().ToPlan();

        Assert.Equal("1", string.Join(" ", plan.Checked));
        Assert.Equal("2", string.Join(" ", plan.NonNull));
        Assert.Equal("(3, 1)", string.Join(" ", plan.CheckedDimensions));
    }

    [Fact]
    public void MissingSlotSetsFail()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayAccessFacts(null!, []));
        Assert.Throws<ArgumentNullException>(() => new ArrayAccessFacts([], null!));
    }

    private static ArrayAccessFacts Filled()
    {
        var facts = Facts();
        facts.CheckedAccesses.Add(1);
        facts.NonNull.Add(2);
        facts.Dimensions.Add((3, 1));
        facts.CheckedReferences.Add(Arg(0));
        facts.CheckedPairs.Add((Arg(0), From(Arg(1))));
        facts.CheckedDimensions.Add((Arg(0), 0, From(Arg(1))));
        facts.CheckedRows.Add(Row(Arg(0), From(Arg(1))));
        facts.CheckedRowPairs.Add((Row(Arg(0), From(Arg(1))), Constant(0)));
        facts.Unproven.Add((0, 5, Arg(0)));
        facts.AccessedBlocks[Arg(0)] = [0];
        facts.UnprovenPairs.Add((0, 6, Arg(0), From(Arg(1))));
        facts.PairBlocks[(Arg(0), From(Arg(1)))] = [0];
        return facts;
    }
}

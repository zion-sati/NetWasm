// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// An element access of a one-dimensional array at offset 7 of block 3, its array held in a slot or a row: a repeat of
// an earlier access in the block skips both checks, an access of an array the block checked skips its null check, a
// stable array's access at a stable index is left for the dominance pass. The facts after it, as one line.
public sealed class ElementAccessRecorderTests
{
    [Theory]
    [InlineData("first", "refs=a0 pairs=a0[a1]")]
    [InlineData("repeat", "checked=7 refs=a0 pairs=a0[a1]")]
    [InlineData("other index", "nonnull=7 refs=a0 pairs=a0[#2],a0[a1]")]
    [InlineData("stable pair", "refs=a0 pairs=a0[a1] unproven=3:7:a0 accessed=a0@3 unprovenpairs=3:7:a0[a1] pairblocks=a0[a1]@3")]
    [InlineData("stable repeat", "checked=7 refs=a0 pairs=a0[a1] pairblocks=a0[a1]@1+3")]
    [InlineData("stable constant index", "refs=a0 pairs=a0[#2] unproven=3:7:a0 accessed=a0@3 unprovenpairs=3:7:a0[#2] pairblocks=a0[#2]@3")]
    [InlineData("unstable index", "refs=a0 pairs=a0[a1] unproven=3:7:a0 accessed=a0@3")]
    [InlineData("unknown index", "refs=a0")]
    [InlineData("stable unknown index", "refs=a0 unproven=3:7:a0 accessed=a0@3")]
    [InlineData("stelem", "refs=a0 pairs=a0[a1]")]
    [InlineData("stelem.ref", "refs=a0 pairs=a0[a1]")]
    [InlineData("ldelema", "refs=a0 pairs=a0[a1]")]
    [InlineData("exposed array", "")]
    [InlineData("exposed index", "")]
    [InlineData("long index", "")]
    [InlineData("row first", "rows=a0[a1] rowpairs=a0[a1][a2]")]
    [InlineData("row repeat", "checked=7 rows=a0[a1] rowpairs=a0[a1][a2]")]
    [InlineData("row checked", "nonnull=7 rows=a0[a1] rowpairs=a0[a1][a2]")]
    [InlineData("row unknown index", "rows=a0[a1]")]
    [InlineData("row stelem.ref", "rows=a0[a1] rowpairs=a0[a1][a2]")]
    [InlineData("row exposed", "")]
    [InlineData("row index exposed", "")]
    [InlineData("row long index", "")]
    [InlineData("unknown array", "")]
    public void AnElementAccessRecordsWhatItProves(string shape, string after)
    {
        var row = Row(Arg(0), From(Arg(1)));
        var facts = shape switch
        {
            "stable pair" or "stable repeat" => Facts(stable: [Arg(0), Arg(1)]),
            "stable constant index" or "unstable index" or "stable unknown index" => Facts(stable: [Arg(0)]),
            "exposed array" or "row exposed" => Facts(exposed: [Arg(0)]),
            "exposed index" => Facts(exposed: [Arg(1)]),
            "row index exposed" => Facts(exposed: [Arg(2)]),
            _ => Facts(),
        };
        if (shape is "repeat" or "stable repeat")
        {
            facts.CheckedReferences.Add(Arg(0));
            facts.CheckedPairs.Add((Arg(0), From(Arg(1))));
        }
        if (shape == "stable repeat") facts.PairBlocks[(Arg(0), From(Arg(1)))] = [1];
        if (shape == "other index")
        {
            facts.CheckedReferences.Add(Arg(0));
            facts.CheckedPairs.Add((Arg(0), Constant(2)));
        }
        if (shape is "row repeat" or "row checked") facts.CheckedRows.Add(row);
        if (shape == "row repeat") facts.CheckedRowPairs.Add((row, From(Arg(2))));
        ArrayAccessOrigin[] origins = shape switch
        {
            "stable constant index" => [From(Arg(0)), Constant(2)],
            "unknown index" or "stable unknown index" => [From(Arg(0)), ArrayAccessOrigin.Unknown],
            "stelem" or "stelem.ref" => [From(Arg(0)), From(Arg(1)), From(Arg(2))],
            "row first" or "row repeat" or "row checked" or "row exposed" or "row index exposed" or "row long index" =>
                [RowOf(Arg(0), From(Arg(1))), From(Arg(2))],
            "row unknown index" => [RowOf(Arg(0), From(Arg(1))), ArrayAccessOrigin.Unknown],
            "row stelem.ref" => [RowOf(Arg(0), From(Arg(1))), From(Arg(2)), From(Arg(3))],
            "unknown array" => [ArrayAccessOrigin.Unknown, From(Arg(1))],
            _ => [From(Arg(0)), From(Arg(1))],
        };
        CliValueKind[] stack = shape switch
        {
            "stelem" => [Reference, I4, I4],
            "stelem.ref" or "row stelem.ref" => [Reference, I4, Reference],
            "long index" or "row long index" => [Reference, CliValueKind.I8],
            _ => [Reference, I4],
        };
        var operation = shape switch
        {
            "stelem" => CilOperation.StoreArrayElement,
            "stelem.ref" or "row stelem.ref" => CilOperation.StoreArrayElementReference,
            "ldelema" => CilOperation.LoadArrayElementAddress,
            _ => CilOperation.LoadArrayElement,
        };

        new ElementAccessRecorder().Record(Site(operation, origins, stack), facts);

        Assert.Equal(after, Describe(facts));
    }

    [Fact]
    public void ItRecordsTheFiveOneDimensionalElementAccesses() =>
        Assert.Equal(
        [
            CilOperation.LoadArrayElement, CilOperation.LoadArrayElementReference, CilOperation.LoadArrayElementAddress,
            CilOperation.StoreArrayElement, CilOperation.StoreArrayElementReference,
        ], new ElementAccessRecorder().Operations);

    [Fact]
    public void MissingFactsFail() =>
        Assert.Throws<ArgumentNullException>(() =>
            new ElementAccessRecorder().Record(Site(CilOperation.LoadArrayElement, [From(Arg(0)), From(Arg(1))], [Reference, I4]), null!));
}

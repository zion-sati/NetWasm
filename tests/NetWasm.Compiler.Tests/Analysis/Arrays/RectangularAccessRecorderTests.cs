// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// A rectangular access at offset 7 of block 3, its array held in a slot: each dimension whose index an earlier access
// to the same array in the block checked against it skips that check; its array's null check is a dereference.
public sealed class RectangularAccessRecorderTests
{
    [Theory]
    [InlineData("first", "refs=a0 blockdims=a0.0[a1],a0.1[a2]")]
    [InlineData("repeat one dimension", "nonnull=7 dims=7:1 refs=a0 blockdims=a0.0[a1],a0.1[a2]")]
    [InlineData("unknown position", "refs=a0 blockdims=a0.1[a2]")]
    [InlineData("exposed position", "refs=a0 blockdims=a0.1[a2]")]
    [InlineData("store", "refs=a0 blockdims=a0.0[a1],a0.1[a2]")]
    [InlineData("address", "refs=a0 blockdims=a0.0[a1],a0.1[a2]")]
    [InlineData("stable", "refs=a0 blockdims=a0.0[a1],a0.1[a2] unproven=3:7:a0 accessed=a0@3")]
    [InlineData("rank 1", "")]
    [InlineData("short stack", "")]
    [InlineData("unknown array", "")]
    [InlineData("exposed array", "")]
    public void ARectangularAccessRecordsTheDimensionsItChecks(string shape, string after)
    {
        var facts = shape switch
        {
            "exposed position" => Facts(exposed: [Arg(1)]),
            "stable" => Facts(stable: [Arg(0)]),
            "exposed array" => Facts(exposed: [Arg(0)]),
            _ => Facts(),
        };
        if (shape == "repeat one dimension")
        {
            facts.CheckedReferences.Add(Arg(0));
            facts.CheckedDimensions.Add((Arg(0), 1, From(Arg(2))));
        }
        ArrayAccessOrigin[] origins = shape switch
        {
            "unknown position" => [From(Arg(0)), ArrayAccessOrigin.Unknown, From(Arg(2))],
            "store" => [From(Arg(0)), From(Arg(1)), From(Arg(2)), From(Arg(3))],
            "short stack" => [From(Arg(1)), From(Arg(2))],
            "unknown array" => [ArrayAccessOrigin.Unknown, From(Arg(1)), From(Arg(2))],
            _ => [From(Arg(0)), From(Arg(1)), From(Arg(2))],
        };
        CliValueKind[] stack = shape switch
        {
            "store" => [Reference, I4, I4, I4],
            "short stack" => [I4, I4],
            _ => [Reference, I4, I4],
        };
        var operation = shape switch
        {
            "store" => CilOperation.StoreRectangularArrayElement,
            "address" => CilOperation.LoadRectangularArrayElementAddress,
            _ => CilOperation.LoadRectangularArrayElement,
        };

        new RectangularAccessRecorder(new RectangularRankFinder())
            .Record(Site(operation, origins, stack, Grid(shape == "rank 1" ? 1 : 2)), facts);

        Assert.Equal(after, Describe(facts));
    }

    [Fact]
    public void ItRecordsTheThreeRectangularAccesses() =>
        Assert.Equal(
        [
            CilOperation.LoadRectangularArrayElement, CilOperation.StoreRectangularArrayElement,
            CilOperation.LoadRectangularArrayElementAddress,
        ], new RectangularAccessRecorder(new RectangularRankFinder()).Operations);

    [Fact]
    public void MissingFactsFail() =>
        Assert.Throws<ArgumentNullException>(() => new RectangularAccessRecorder(new RectangularRankFinder())
            .Record(Site(CilOperation.LoadRectangularArrayElement, [From(Arg(0)), From(Arg(1)), From(Arg(2))], [Reference, I4, I4], Grid(2)),
                null!));

    private static CilOperand.TypeIdentity Grid(int rank) =>
        new CilOperand.TypeIdentity(CliTypeIdentity.Array(CliTypeIdentity.FromStackKind(CliValueKind.I4), rank));
}

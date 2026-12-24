// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncNestedRunFinderTests
{
    private readonly RuntimeAsyncNestedRunFinder _finder = new();

    [Fact]
    public void GivesBlocksThatHoldFewerAwaitsStartsOfTheirOwn()
    {
        var body = Body(Steps(), Block(0, 6), Block(0, 3), Block(0, 1));

        var runs = Assert.Single(_finder.Find(body, [Site(1, 1), Site(2, 4)], [Outer()]));

        Assert.Equal(0, runs.Key);
        Assert.Equal(2, runs.Value.Length);
        var held = runs.Value[0];
        Assert.Equal((0, 2, true, 0), (held.Point!.Start, held.Point.End, held.Point.IsProtected, held.Point.Head));
        Assert.Equal([1], held.Regions);
        Assert.Null(runs.Value[1].Point);
        Assert.Equal([2], runs.Value[1].Regions);
        Assert.NotSame(held.Start, runs.Value[1].Start);
    }

    [Fact]
    public void SharesOneStartAmongBlocksThatHoldTheSameAwaits()
    {
        var body = Body(Steps(), Block(0, 6), Block(0, 5));

        Assert.Empty(_finder.Find(body, [Site(1, 1)], [Outer()]));
    }

    [Fact]
    public void IgnoresBlocksThatStartWhereNoProtectedPointDoes()
    {
        var body = Body(Steps(), Block(0, 6), Block(0, 3));
        var loop = new RuntimeAsyncPoint(0, 5, false, 0);

        Assert.Empty(_finder.Find(body, [Site(1, 1), Site(2, 4)], [loop]));
    }

    private static RuntimeAsyncPoint Outer() => new(0, 5, true, 0);

    private static CilExceptionRegion Block(int start, int length) =>
        Region(CilExceptionRegionKind.Finally, start, length, 6, 1);

    private static ImmutableArray<CilInstruction> Steps() => [.. Enumerable.Range(0, 8)
        .Select(offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None()))];
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

using static ZoneBodies;

// The zone tree and the zone sets answer the same questions about nesting zones.
public sealed class ExceptionZoneIndexTests
{
    // A try [0, 12) holding a try [1, 3) with a catch [3, 5) and a try [5, 7) with a filter [7, 8) and handler [8, 9);
    // then the outer finally [12, 16) holding a try [13, 14) with a fault [14, 15). Offsets 0..20 and -1, with a gap in
    // the instructions at 10 (an offset inside an instruction).
    private static readonly CilMethodBody Method = Body(CliValueKind.Void, 1, [],
        [.. Enumerable.Range(0, 18).Where(static offset => offset != 10).Select(static offset => I(offset, CilOperation.Nop))]) with
    {
        ExceptionRegions =
        [
            Region(CilExceptionRegionKind.Catch, 1, 2, 3, 2),
            Region(CilExceptionRegionKind.Filter, 5, 2, 8, 1, 7),
            Region(CilExceptionRegionKind.Fault, 13, 1, 14, 1),
            Region(CilExceptionRegionKind.Finally, 0, 12, 12, 6),
        ],
    };

    private static ImmutableArray<ExceptionZone> Zones => new ExceptionZoneLister().List(Method);

    private static ExceptionZoneIndex Tree => new NestedZoneBuilder().Build(Method, Zones)!;

    private static ExceptionZoneIndex Sets => new ZoneSetBuilder().Build(Method, Zones);

    [Fact]
    public void BothIndexesAnswerEveryQuestionAlike()
    {
        var tree = Tree;
        var sets = Sets;
        Assert.IsType<NestedZoneIndex>(tree);
        Assert.IsType<ZoneSetIndex>(sets);
        int[] offsets = [-1, .. Enumerable.Range(0, 20)];
        foreach (var at in offsets)
        {
            Assert.Equal(sets.InAny(at), tree.InAny(at));
            Assert.Equal(sets.InFilter(at), tree.InFilter(at));
            Assert.Equal(sets.InFinallyOrFault(at), tree.InFinallyOrFault(at));
            Assert.Equal(sets.InCatch(at), tree.InCatch(at));
            if (sets.InAny(at)) Assert.Equal(sets.OnlyInTries(at), tree.OnlyInTries(at));
            foreach (var to in offsets)
            {
                Assert.Equal(sets.Same(at, to), tree.Same(at, to));
                Assert.Equal(sets.LeavesFilterFinallyOrFault(at, to), tree.LeavesFilterFinallyOrFault(at, to));
                Assert.Equal(sets.Enters(at, to), tree.Enters(at, to));
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaysWhatIsAroundAnOffset(bool nested)
    {
        var zones = nested ? Tree : Sets;

        Assert.True(zones.InAny(0));
        Assert.True(zones.InAny(17));
        // Past the method, after the handler that ends with it.
        Assert.False(zones.InAny(19));
        Assert.True(zones.InFilter(7));
        Assert.False(zones.InFilter(8));
        Assert.True(zones.InCatch(3));
        Assert.True(zones.InFinallyOrFault(12));
        Assert.True(zones.OnlyInTries(1));
        Assert.False(zones.OnlyInTries(3));
        Assert.True(zones.Same(1, 2));
        Assert.False(zones.Same(1, 3));
        Assert.True(zones.LeavesFilterFinallyOrFault(14, 1));
        Assert.False(zones.LeavesFilterFinallyOrFault(1, 3));
        Assert.True(zones.Enters(0, 1));
        Assert.False(zones.Enters(1, 0));
    }

    [Fact]
    public void TheTreeHoldsTheLongerOfZonesThatStartTogetherAndTheEarlierOfEqualOnes()
    {
        ImmutableArray<ExceptionZone> zones =
        [
            new(ExceptionZoneKind.Catch, 0, 4, 0, 1),
            new(ExceptionZoneKind.Try, 0, 8, 0, 8),
            new(ExceptionZoneKind.Try, 0, 4, 1, 4),
        ];

        var tree = new NestedZoneBuilder().Build(Nops(9), zones)!;

        Assert.True(tree.InCatch(1));
        Assert.False(tree.OnlyInTries(1));
        Assert.True(tree.OnlyInTries(5));
        Assert.True(tree.Enters(5, 1));
        Assert.False(tree.Enters(1, 5));
    }

    [Theory]
    [InlineData(0, 4, 4, 2, 6)]
    public void TheTreeDoesNotIndexZonesThatOverlap(int firstTry, int firstLength, int firstHandler, int secondTry, int secondLength)
    {
        var body = Nops(20,
            Region(CilExceptionRegionKind.Catch, firstTry, firstLength, firstHandler + 6, 1),
            Region(CilExceptionRegionKind.Catch, secondTry, secondLength, 15, 1));

        Assert.Null(new NestedZoneBuilder().Build(body, new ExceptionZoneLister().List(body)));
        Assert.True(new ZoneSetBuilder().Build(body, new ExceptionZoneLister().List(body)).InAny(5));
    }
}

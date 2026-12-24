// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Continuations;
using static NetWasm.Compiler.GarbageCollection.Tests.Continuations.ContinuationFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// The endfinally blocks that end each cleanup region.
public sealed class CleanupEndFinderTests
{
    private readonly CleanupEndFinder _finder = new();

    [Fact]
    public void AnEndfinallyEndsTheShortestCleanupHandlerAroundIt()
    {
        var method = Nested();

        var ends = _finder.Find(method.Body.ExceptionRegions, Blocks(method, 6, 0, 4));

        Assert.Equal(Blocks(method, 6), ends[0]);
        Assert.Equal(Blocks(method, 4), ends[1]);
        Assert.Equal(2, ends.Count);
    }

    [Fact]
    public void RegionsSharingAHandlerShareItsEnd()
    {
        var method = Body([I(0, CilOperation.Leave, 4), I(1, CilOperation.Leave, 4), I(2, CilOperation.Nop),
            I(3, CilOperation.EndFinally), I(4, CilOperation.Return)],
            [Cleanup(CilExceptionRegionKind.Finally, 0, 2, 2, 2)]);
        var region = method.Body.ExceptionRegions[0];

        var ends = _finder.Find([region, region with { TryLength = 1, Kind = CilExceptionRegionKind.Fault }], Blocks(method, 2));

        Assert.All(ends, blocks => Assert.Equal(Blocks(method, 2), blocks));
    }

    [Fact]
    public void AnEndfinallyInNoCleanupHandlerEndsNone()
    {
        var method = Nested();
        var after = Cleanup(CilExceptionRegionKind.Finally, 0, 1, 1, 1);

        var ends = _finder.Find([Catch(0, 2, 2, 7), after, Cleanup(CilExceptionRegionKind.Finally, 0, 1, 8, 5)], Blocks(method, 4));

        Assert.All(ends, Assert.Empty);
        Assert.Equal(3, ends.Count);
    }

    [Fact]
    public void RejectsMissingBlocks() => Assert.Throws<ArgumentNullException>("blocks", () => _finder.Find([], null!));

    // A finally (2..8) with a try and finally (4..5) of its own.
    private static ManagedMethodBody Nested() => Body(
        [Call(0), I(1, CilOperation.Leave, 9), I(2, CilOperation.Nop), I(3, CilOperation.Leave, 6),
         I(4, CilOperation.Nop), I(5, CilOperation.EndFinally), I(6, CilOperation.Nop), I(7, CilOperation.Nop),
         I(8, CilOperation.EndFinally), I(9, CilOperation.Return)],
        [Cleanup(CilExceptionRegionKind.Finally, 0, 2, 2, 7), Cleanup(CilExceptionRegionKind.Finally, 2, 2, 4, 2)]);
}

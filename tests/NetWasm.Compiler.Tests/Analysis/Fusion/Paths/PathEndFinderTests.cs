// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

public sealed class PathEndFinderTests
{
    private static int? Find(CilMethodBody body, int first, int last, int limit = 100) => new PathEndFinder().Find(body, first, last, limit);

    private static CilBuilder Nops(int count)
    {
        var code = new CilBuilder();
        for (var index = 0; index < count; index++) code.Op(CilOperation.Nop);
        return code;
    }

    private static CilExceptionRegion Region(int start, int length, int handler, int handlerLength, int? filter = null) =>
        new(filter is null ? CilExceptionRegionKind.Finally : CilExceptionRegionKind.Filter, start, length, handler, handlerLength, null, filter);

    [Fact]
    public void ARunEndsAfterItsLastInstruction()
    {
        Assert.Equal(4, Find(Body(Nops(6).Return()), 1, 3));
        Assert.Equal(4, Find(Body(Nops(6).Return()), 1, 3, limit: 4));
        Assert.Null(Find(Body(Nops(6).Return()), 1, 3, limit: 3));
    }

    // The whole loop, and a later one that goes back into it.
    [Fact]
    public void ALaterBranchBackIntoTheRunIsPartOfIt()
    {
        var body = Body(Nops(2).Label("start").Op(CilOperation.Nop).Op(CilOperation.Nop).Label("again").Branch(CilOperation.Branch, "start")
            .Branch(CilOperation.Branch, "again").Return());

        Assert.Equal(6, Find(body, 1, 2));
        Assert.Null(Find(body, 1, 2, limit: 5));
    }

    [Fact]
    public void ABranchBackToBeforeTheRunIsNot() =>
        Assert.Equal(3, Find(Body(Nops(1).Label("start").Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop)
            .Branch(CilOperation.Branch, "start").Return()), 2, 2));

    // From its try block to the end of its handler, or of the last part where the handler comes first.
    [Fact]
    public void ARegionThatStartsInTheRunIsInItWhole()
    {
        Assert.Equal(6, Find(Body(Nops(8).Return(), Region(2, 2, 4, 2)), 1, 2));
        Assert.Equal(7, Find(Body(Nops(8).Return(), Region(2, 2, 6, 1, filter: 4)), 1, 2));
        Assert.Equal(6, Find(Body(Nops(8).Return(), Region(4, 2, 2, 2)), 1, 2));
    }

    [Fact]
    public void ARegionThatHoldsTheRunStaysAroundIt()
    {
        Assert.Equal(3, Find(Body(Nops(8).Return(), Region(1, 4, 5, 2)), 1, 2));
        Assert.Equal(5, Find(Body(Nops(8).Return(), Region(0, 5, 5, 2)), 1, 4));
    }

    [Fact]
    public void ARunThatLeavesTheRegionItStartsInHasNoEnd() =>
        Assert.Null(Find(Body(Nops(8).Return(), Region(0, 3, 3, 2)), 1, 3));

    // The run starts in the filter, which its handler follows.
    [Fact]
    public void AFilterIsPartOfItsHandler() => Assert.Null(Find(Body(Nops(8).Return(), Region(2, 2, 6, 1, filter: 4)), 5, 7));

    // A branch cannot enter a try block, so a run cannot go on with one to its start. One that never gets there ends before it.
    [Fact]
    public void ARegionTheRunFallsIntoIsInItWhole()
    {
        Assert.Equal(8, Find(Body(Nops(9).Return(), Region(4, 2, 6, 2)), 1, 3));
        Assert.Null(Find(Body(Nops(9).Return(), Region(4, 2, 6, 2)), 1, 3, limit: 7));
        Assert.Equal(4, Find(Body(Nops(3).Branch(CilOperation.Branch, "end").Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop)
            .Op(CilOperation.Nop).Label("end").Return(), Region(4, 2, 6, 2)), 1, 3));
        Assert.Equal(2, Find(Body(Nops(1).Return()), 0, 1));
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>(() => Find(null!, 0, 0));
}

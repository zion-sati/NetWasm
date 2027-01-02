// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static JoinedBodies;
using static ObjectReplacementFixtures;

public sealed class PathLocalFinderTests
{
    private static int[] Find(CilMethodBody body, int end, int join = 5) => [.. new PathLocalFinder().Find(Validated(body).Graph, join, end)];

    private static CilBuilder Stored(CilBuilder code, int local) => code.Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, local);

    private static CilBuilder Read(CilBuilder code, int local) => code.Load(local).Op(CilOperation.Pop);

    [Fact]
    public void ALocalTheRunStoresBeforeItReadsIsItsOwn() =>
        Assert.Equal([0, 2], Find(Body(Read(Read(Stored(Joined().Local(CilOperation.StoreLocal, 0), 2), 0), 2).Return()), 12));

    // Before the join, and after the end in the block the run ends in.
    [Fact]
    public void ALocalUsedOutsideTheRunIsNot()
    {
        Assert.Empty(Find(Body(Read(Joined().Local(CilOperation.StoreLocal, 0), 0).Return()), 6));
        Assert.Empty(Find(Body(Read(Joined().Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "last").Label("last").Op(CilOperation.Nop), 0).Return()), 8));
    }

    // What another part stores and reads itself is no use of the run's.
    [Fact]
    public void ALocalThatOtherCodeStoresBeforeItReadsIsStillItsOwn()
    {
        Assert.Equal([0], Find(Body(Stored(new CilBuilder(), 0).Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join").Label("join")
            .Local(CilOperation.StoreLocal, 0).Return()), 5, join: 4));
        Assert.Equal([0], Find(Body(Read(Stored(Read(Joined().Local(CilOperation.StoreLocal, 0), 0), 0), 0).Return()), 8));
    }

    // The try's only block begins in the run and ends after it: its handler can come from either side.
    [Theory]
    [InlineData(CilExceptionRegionKind.Fault)]
    [InlineData(CilExceptionRegionKind.Finally)]
    public void AHandlerOfTheBlockTheRunEndsInReadsWhatEitherSideStored(CilExceptionRegionKind kind)
    {
        var code = Read(Joined().Local(CilOperation.StoreLocal, 0).Op(CilOperation.Nop).Op(CilOperation.Nop).Branch(CilOperation.Leave, "end"), 0)
            .Op(CilOperation.EndFinally).Label("end").Return();

        Assert.Empty(Find(Body(code, new CilExceptionRegion(kind, 6, 3, 9, 3, null, null)), 7));
    }

    [Fact]
    public void ALocalReadFirstIsNot() => Assert.Empty(Find(Body(Stored(Read(Joined().Op(CilOperation.Pop), 0), 0).Return()), 10));

    [Fact]
    public void ALocalWithAnAddressOrAPlaceIsNot()
    {
        Assert.Empty(Find(Body(Joined().Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Return()), 8));
        Assert.Empty(Find(Body(Joined().Local(CilOperation.StoreLocal, 0).Return()) with { PinnedLocals = [0] }, 6));
    }

    // The first is stored on one of two paths, the second on both.
    [Fact]
    public void ALocalStoredOnEveryPathToItsReadIsItsOwn() =>
        Assert.Equal([1], Find(Body(Read(Read(Stored(Stored(Stored(Joined().Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 1)
            .Branch(CilOperation.BranchIfTrue, "other"), 0), 1).Branch(CilOperation.Branch, "both").Label("other"), 1).Label("both"), 0), 1).Return()), 19));

    // The second pass of the loop reads what the first stored.
    [Fact]
    public void ALocalALoopReadsBeforeItStoresIsNot() =>
        Assert.Equal([1], Find(Body(Read(Stored(Stored(Read(Joined().Op(CilOperation.Pop).Label("start"), 0), 0), 1), 1).Op(CilOperation.LoadInt32, 1)
            .Branch(CilOperation.BranchIfTrue, "start").Return()), 16));

    // The branch at 1 goes past the store.
    [Fact]
    public void ALocalReadWhereTheRunIsEnteredInItsMiddleIsNot() =>
        Assert.Empty(Find(Body(Read(Stored(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "middle")
            .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join").Label("join").Op(CilOperation.Pop), 0).Label("middle"), 0).Return()), 9, join: 4));

    // The try stores the first at its start; the second was stored before it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandlerReadsWhatWasStoredBeforeItsRegion(bool filtered)
    {
        var code = Stored(Stored(Joined().Op(CilOperation.Pop), 1), 0).Op(CilOperation.Nop).Branch(CilOperation.Leave, "end");
        code = filtered
            ? Read(Read(code.Op(CilOperation.Pop), 0), 1).Op(CilOperation.LoadInt32, 1).Op(CilOperation.EndFilter).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end")
            : Read(Read(code, 0), 1).Op(CilOperation.EndFinally);
        var region = filtered
            ? new CilExceptionRegion(CilExceptionRegionKind.Filter, 8, 4, 19, 2, null, 12)
            : new CilExceptionRegion(CilExceptionRegionKind.Finally, 8, 4, 12, 5, null, null);

        Assert.Equal([1], Find(Body(code.Label("end").Return(), region), filtered ? 21 : 17));
    }

    // The run is part of a try and raises nothing: its leave enters the finally, which reads the local.
    [Fact]
    public void ALocalAFinallyOutsideTheRunReadsIsNot()
    {
        var code = Read(Joined().Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Leave, "end"), 0).Op(CilOperation.EndFinally).Label("end").Return();

        Assert.Empty(Find(Body(code, new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 7, 7, 3, null, null)), 7));
    }

    // The run is part of a finally inside a try, and raises nothing either: the exception that brought it there goes on.
    [Fact]
    public void ALocalAnOuterHandlerReadsAfterTheRunsFinallyIsNot()
    {
        var code = new CilBuilder().Branch(CilOperation.Leave, "done").Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "new")
            .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join").Label("new").Op(CilOperation.LoadNull).Label("join").Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.EndFinally).Label("done").Branch(CilOperation.Leave, "end");
        code = Read(code, 0).Op(CilOperation.EndFinally).Label("end").Return();

        Assert.Empty(Find(Body(code, new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 7, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Fault, 0, 9, 9, 3, null, null)), 8, join: 6));
    }

    // A filter runs ahead of the finallys inside its try.
    [Fact]
    public void ALocalAFilterStoresIsNot()
    {
        var code = Stored(Joined().Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Leave, "end").Op(CilOperation.Pop), 0).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.EndFilter).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end").Return();

        Assert.Empty(Find(Body(code, new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 7, 12, 2, null, 7)), 6));
    }

    // The leave in the run runs a finally of the other code, which stores the local on the way to its target.
    [Fact]
    public void ALocalAFinallyOutsideTheRunStoresIsNot()
    {
        var code = Read(Stored(Joined().Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Leave, "after"), 0).Op(CilOperation.EndFinally).Label("after"), 0).Return();

        Assert.Empty(Find(Body(code, new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 7, 7, 3, null, null)), 7));
    }

    // As before, but the leave's target comes ahead of the finally and is part of the run.
    [Fact]
    public void ALocalAFinallyOutsideTheRunStoresForTheRunIsNot()
    {
        var code = Stored(Read(Joined().Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Leave, "after").Label("after"), 0).Return(), 0).Op(CilOperation.EndFinally);

        Assert.Empty(Find(Body(code, new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 7, 10, 3, null, null)), 10));
    }

    // Nothing leads into the run from the other code, which goes on in the run's only block.
    [Fact]
    public void ALocalReadAfterARunAtTheMethodsStartIsNot() =>
        Assert.Empty(Find(Body(Read(Read(Stored(new CilBuilder(), 0), 0), 0).Return()), 4, join: 0));

    [Fact]
    public void AGraphIsRequired() => Assert.Throws<ArgumentNullException>(() => new PathLocalFinder().Find(null!, 0, 0));
}

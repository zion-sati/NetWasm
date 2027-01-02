// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;

public sealed class RegionLocalVerifierTests
{
    private static readonly CilExceptionRegion Protected = Region(CilExceptionRegionKind.Finally, 2, 3, 5, 3);

    private static RegionLocalVerifier Verifier() => new(new ControlFlowGraphBuilderFactory().Create());

    // local 1 is made, then used and cleaned up in the region, 2 to 7; the code goes on at 8.
    private static bool Ends(Func<CilBuilder, CilBuilder> after, params CilExceptionRegion[] others) => Verifier().EndsWith(
        Body(after(new CilBuilder().Label("start").New(1).Load(1).Call(Next).Branch(CilOperation.Leave, "end")
            .Load(1).Call(Dispose).Op(CilOperation.EndFinally).Label("end")), [Protected, .. others]), 1, Protected);

    [Fact]
    public void ALocalNotReadAfterTheRegionEndsWithIt()
    {
        Assert.True(Ends(static code => code.Return()));
        Assert.True(Ends(static code => code.Load(0).Op(CilOperation.Pop).Return()));
    }

    [Fact]
    public void ALocalReadAfterTheRegionDoesNot()
    {
        Assert.False(Ends(static code => code.Load(1).Op(CilOperation.Pop).Return()));
        Assert.False(Ends(static code => code.This().Branch(CilOperation.BranchIfTrue, "read").Return().Label("read").Load(1).Op(CilOperation.Pop).Return()));
    }

    // Around an outer loop the local is given another object first.
    [Fact]
    public void ALocalStoredBeforeItIsReadEndsWithTheRegion()
    {
        Assert.True(Ends(static code => code.This().Branch(CilOperation.BranchIfTrue, "start").Return()));
        Assert.True(Ends(static code => code.New(1).Load(1).Op(CilOperation.Pop).Return()));
    }

    // The object's constructor can throw before the store.
    [Fact]
    public void ALocalReadInAHandlerAroundTheNextStoreDoesNot() =>
        Assert.False(Ends(static code => code.Op(CilOperation.Nop).New(1).Branch(CilOperation.Leave, "last").Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop)
            .Branch(CilOperation.Leave, "last").Label("last").Return(), Region(CilExceptionRegionKind.Catch, 9, 3, 12, 4)));

    // An exception that leaves the region.
    [Fact]
    public void ALocalReadInAHandlerAroundTheRegionDoesNot() =>
        Assert.False(Ends(static code => code.Branch(CilOperation.Leave, "last").Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop)
            .Branch(CilOperation.Leave, "last").Label("last").Return(), Region(CilExceptionRegionKind.Catch, 2, 7, 9, 4)));

    [Fact]
    public void NoLocalEndsWithARegionBesideAnExceptionFilter() =>
        Assert.False(Ends(static code => code.Branch(CilOperation.Leave, "last").Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 1)
            .Op(CilOperation.EndFilter).Op(CilOperation.Pop).Branch(CilOperation.Leave, "last").Label("last").Return(),
            Region(CilExceptionRegionKind.Filter, 2, 7, 12, 2) with { FilterOffset = 9 }));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new RegionLocalVerifier(null!));
        Assert.Throws<ArgumentNullException>(() => Verifier().EndsWith(null!, 1, Protected));
        Assert.Throws<ArgumentNullException>(() => Verifier().EndsWith(Body(new CilBuilder().Return()), 1, null!));
    }
}

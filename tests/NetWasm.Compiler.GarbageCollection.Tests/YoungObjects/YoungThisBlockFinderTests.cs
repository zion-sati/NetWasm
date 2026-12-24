// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// Whether each block of a constructor whose this is young at entry starts with it still young.
public sealed class YoungThisBlockFinderTests
{
    private readonly YoungThisBlockFinder _finder = new();

    [Fact]
    public void AMethodWhoseThisIsNotYoungAtEntryHasNone() =>
        Assert.Null(_finder.Find(Body([(CilOperation.Nop, None), (CilOperation.Return, None)]), Safepoints()));

    [Theory]
    [InlineData(CilOperation.StoreArgument, 0, true)]
    [InlineData(CilOperation.LoadArgumentAddress, 0, true)]
    [InlineData(CilOperation.StoreArgument, 1, false)]
    [InlineData(CilOperation.LoadArgumentAddress, 1, false)]
    public void ABodyThatStoresToThisOrTakesItsAddressHasNone(CilOperation operation, int argument, bool none)
    {
        var body = Body([(CilOperation.Nop, None), (operation, Idx(argument)), (CilOperation.Return, None)], youngThis: true);

        Assert.Equal(none, _finder.Find(body, Safepoints()) is null);
    }

    [Fact]
    public void WithExceptionRegionsOnlyTheFirstBlockStartsYoung()
    {
        // 0 nop; 1 leave 3; 2 endfinally; 3 ret, a try of the first two
        var body = Body([(CilOperation.Nop, None), (CilOperation.Leave, Tgt(3)), (CilOperation.EndFinally, None), (CilOperation.Return, None)],
            youngThis: true, regions: [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)]);

        Assert.Equal([true, false, false], _finder.Find(body, Safepoints())!);
    }

    [Fact]
    public void ABodyWithOneBlockStartsYoung() =>
        Assert.Equal([true], _finder.Find(Body([(CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Return, None)], youngThis: true), Safepoints())!);

    // A block that has a safepoint ends with this no longer young.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ABlockAfterOneWithASafepointStartsOld(bool safepoint, bool young)
    {
        // 0 nop; 1 br 2; 2 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.Branch, Tgt(2)), (CilOperation.Return, None)], youngThis: true);

        Assert.Equal([true, young], _finder.Find(body, safepoint ? Safepoints(0) : Safepoints())!);
    }

    // A block starts with this young only when every block that leads to it ends with it young.
    [Theory]
    [InlineData(false, new[] { true, true, true, true })]
    [InlineData(true, new[] { true, true, true, false })]
    public void AJoinIsYoungOnlyWhenEveryPathToItIs(bool safepointOnOnePath, bool[] expected)
    {
        // 0 nop; 1 brtrue 4; 2 nop; 3 br 5; 4 nop; 5 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.BranchIfTrue, Tgt(4)), (CilOperation.Nop, None), (CilOperation.Branch, Tgt(5)),
            (CilOperation.Nop, None), (CilOperation.Return, None)], youngThis: true);

        Assert.Equal(expected, _finder.Find(body, safepointOnOnePath ? Safepoints(2) : Safepoints())!);
    }

    [Fact]
    public void ABlockNoBranchReachesStartsOld()
    {
        // 0 ret; 1 ret
        var body = Body([(CilOperation.Return, None), (CilOperation.Return, None)], youngThis: true);

        Assert.Equal([true, false], _finder.Find(body, Safepoints())!);
    }

    // A loop whose body has a safepoint is old at its head, and so is what follows it.
    [Theory]
    [InlineData(false, new[] { true, true, true })]
    [InlineData(true, new[] { true, false, false })]
    public void ALoopWhoseBodyCollectsIsOldAtItsHead(bool safepointInLoop, bool[] expected)
    {
        // 0 nop; 1 nop; 2 brtrue 1; 3 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.BranchIfTrue, Tgt(1)), (CilOperation.Return, None)],
            youngThis: true);

        Assert.Equal(expected, _finder.Find(body, safepointInLoop ? Safepoints(1) : Safepoints())!);
    }

    // The caller enters the first block with this young, but the loop comes back to it after what its body collected.
    [Theory]
    [InlineData(false, new[] { true, true })]
    [InlineData(true, new[] { false, false })]
    public void ALoopThatStartsTheConstructorIsOldAtItsHeadWhenItCollects(bool safepointInLoop, bool[] expected)
    {
        // 0 nop; 1 brtrue 0; 2 ret
        var body = Body([(CilOperation.Nop, None), (CilOperation.BranchIfTrue, Tgt(0)), (CilOperation.Return, None)], youngThis: true);

        Assert.Equal(expected, _finder.Find(body, safepointInLoop ? Safepoints(0) : Safepoints())!);
    }

    [Fact]
    public void WithExceptionRegionsAFirstBlockABranchEntersAgainStartsOld()
    {
        // 0 nop; 1 nop; 2 leave 4; 3 endfinally; 4 brtrue 0; 5 ret, with a try of 1 and 2
        var body = Body([(CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Leave, Tgt(4)), (CilOperation.EndFinally, None),
            (CilOperation.BranchIfTrue, Tgt(0)), (CilOperation.Return, None)],
            youngThis: true, regions: [new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 2, 3, 1, null, null)]);

        Assert.DoesNotContain(true, _finder.Find(body, Safepoints())!);
    }

    [Fact]
    public void RejectsMissingInput()
    {
        var body = Body([(CilOperation.Return, None)]);

        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, Safepoints()));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(body, null!));
    }
}

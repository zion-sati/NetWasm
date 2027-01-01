// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class ExceptionRegionRemoverTests
{
    private static readonly CilExceptionRegion Inner = new(CilExceptionRegionKind.Fault, 0, 4, 4, 2, null, null);
    private static readonly CilExceptionRegion Outer = new(CilExceptionRegionKind.Finally, 0, 7, 7, 1, null, null);

    // Two leaves in the inner try, 0 to 3: one stays in the outer one, the other goes out of it.
    private static CilMethodBody Body(params CilExceptionRegion[] regions)
    {
        var body = new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "far").Go(CilOperation.Leave, "near").Label("far").Go(CilOperation.Leave, "end")
            .Op(CilOperation.Nop).Op(CilOperation.EndFinally).Label("near").Go(CilOperation.Leave, "end").Op(CilOperation.EndFinally)
            .Label("end").Ld(1).Op(CilOperation.Return).Body();
        return body with { ExceptionRegions = [.. regions] };
    }

    private static (string Code, int Regions) Removed(CilMethodBody body, params CilExceptionRegion[] regions)
    {
        var removed = new ExceptionRegionRemover().Remove(body, regions);
        return (ShownBodies.Show(removed), removed.ExceptionRegions.Length);
    }

    [Fact]
    public void ALeaveOutOfTheRegionAloneBecomesABranch() => Assert.Equal(
        ("LoadArgument:0 BranchIfTrue->3 Branch->6 Leave->8 Nop Nop Leave->8 EndFinally LoadInt32 Return", 1), Removed(Body(Inner, Outer), Inner));

    [Fact]
    public void ALeaveOutOfAnotherRegionStays() => Assert.Equal(
        ("LoadArgument:0 BranchIfTrue->3 Leave->6 Leave->8 Nop EndFinally Branch->8 Nop LoadInt32 Return", 1), Removed(Body(Inner, Outer), Outer));

    [Fact]
    public void WithBothRegionsGoneNoLeaveIsLeft() => Assert.Equal(
        ("LoadArgument:0 BranchIfTrue->3 Branch->6 Branch->8 Nop Nop Branch->8 Nop LoadInt32 Return", 0), Removed(Body(Inner, Outer), Inner, Outer));

    // A leave out of a catch's handler ends the catch.
    [Fact]
    public void ALeaveOutOfAHandlerStaysWithItsRegion()
    {
        var caught = new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 2, 2, new EntityKey(new("fixture"), 0x02000009), null);

        Assert.Equal(("LoadArgument:0 BranchIfTrue->3 Leave->6 Leave->8 Nop EndFinally Branch->8 Nop LoadInt32 Return", 1),
            Removed(Body(caught, Outer), Outer));
    }

    // As a loop's continue is.
    [Fact]
    public void ALeaveToCodeBeforeTheRegionBecomesABranch()
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 1, 2, 1, null, null);
        var body = new IntegerCode().Label("loop").Op(CilOperation.Nop).Go(CilOperation.Leave, "loop").Op(CilOperation.EndFinally)
            .Ld(1).Op(CilOperation.Return).Body(regions: _ => [region]);

        Assert.Equal(("Nop Branch->0 Nop LoadInt32 Return", 0), Removed(body, region));
    }

    // A region of the handler's own goes with it.
    [Fact]
    public void ARegionInsideTheHandlerIsRemovedToo()
    {
        var own = new CilExceptionRegion(CilExceptionRegionKind.Fault, 4, 1, 5, 1, null, null);

        Assert.Equal(1, Removed(Body(own, Inner, Outer), Inner).Regions);
        Assert.Equal(2, Removed(Body(own, Inner, Outer), Outer).Regions);
    }

    // while (true) in the protected block: nothing follows the handler, and a body may not end in a nop.
    [Fact]
    public void AHandlerThatEndsTheMethodEndsInABranchThatNothingRuns()
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Fault, 0, 1, 1, 2, null, null);
        var body = new IntegerCode().Label("loop").Go(CilOperation.Branch, "loop").Op(CilOperation.Call).Op(CilOperation.EndFinally).Body(regions: _ => [region]);

        Assert.Equal(("Branch->0 Nop Branch->2", 0), Removed(body, region));
    }

    // Every other one goes, with its handler and its leave; the regions are given in no order.
    [Fact]
    public void ThousandsOfRegionsSideBySideAreEachRemovedOrKept()
    {
        const int Count = 3000;
        var code = new IntegerCode();
        for (var index = 0; index < Count; index++) code = code.Go(CilOperation.Leave, $"after {index}").Op(CilOperation.EndFinally).Label($"after {index}");
        CilExceptionRegion[] regions = [.. Enumerable.Range(0, Count).Reverse().Select(static index =>
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 2 * index, 1, 2 * index + 1, 1, null, null))];
        var body = code.Op(CilOperation.Return).Body() with { ExceptionRegions = [.. regions] };

        var removed = new ExceptionRegionRemover().Remove(body, [.. regions.Where(static region => region.TryOffset % 4 == 0)]);

        Assert.Equal(regions.Where(static region => region.TryOffset % 4 != 0), removed.ExceptionRegions);
        Assert.Equal(Enumerable.Range(0, 2 * Count).Select(static offset => (offset % 4) switch
        {
            0 => CilOperation.Branch,
            1 => CilOperation.Nop,
            2 => CilOperation.Leave,
            _ => CilOperation.EndFinally,
        }), removed.Instructions.SkipLast(1).Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ExceptionRegionRemover().Remove(null!, []));
        Assert.Throws<ArgumentNullException>(() => new ExceptionRegionRemover().Remove(Body(), null!));
    }
}

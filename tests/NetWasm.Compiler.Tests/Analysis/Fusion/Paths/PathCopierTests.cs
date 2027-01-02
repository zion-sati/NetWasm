// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;
using static ShownBodies;
using static JoinedBodies;

public sealed class PathCopierTests
{
    // The body after the copy, which is one the stack validation takes.
    private static CilMethodBody Copy(CilMethodBody body, JoinedAllocation allocation, int end, params int[] own)
    {
        var copied = new PathCopier(new ReturnTailReader()).Copy(body, allocation, end, [.. own]);
        Validated(copied);
        return copied;
    }

    // The path that fell into the join goes through the copy and on past the original.
    [Fact]
    public void ThePathGoesThroughItsOwnCopy() =>
        Assert.Equal("LoadInt32 BranchIfTrue->4 LoadNull Branch->7 NewObject Pop Branch->8 Pop LoadNull Pop Return",
            Show(Copy(Body(Joined().Op(CilOperation.Pop).Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return()), new(4, 5), 6)));

    // The code after the copy only returns, as short as a branch to it. The return keeps the line of its own statement.
    [Fact]
    public void ACopyThatGoesOnToAReturnReturnsItself()
    {
        var body = Body(Joined().Op(CilOperation.Pop).Op(CilOperation.Nop).Return());
        var line = body.Instructions[^1].LineOffset;

        var copied = Copy(body, new(4, 5), 6);

        Assert.Equal("LoadInt32 BranchIfTrue->4 LoadNull Branch->7 NewObject Pop Return Pop Nop Return", Show(copied));
        Assert.Equal(line, copied.Instructions[6].SequencePointOffset);
    }

    // In place of the branch to the join, and with no branch after a copy that ends in one or returns.
    [Fact]
    public void ACopyReplacesTheBranchToTheJoin() =>
        Assert.Equal("LoadInt32 BranchIfTrue->5 NewObject Pop Return LoadNull Pop Return",
            Show(Copy(Body(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "null")
                .Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1))).Branch(CilOperation.Branch, "join")
                .Label("null").Op(CilOperation.LoadNull).Label("join").Op(CilOperation.Pop).Return()), new(3, 5), 7)));

    // A branch within the run stays in the copy, one out of it goes where the original does.
    [Fact]
    public void BranchesOfTheCopyStayInIt() =>
        Assert.Equal("LoadInt32 BranchIfTrue->4 LoadNull Branch->11 NewObject Pop LoadInt32 BranchIfTrue->6 LoadInt32 BranchIfTrue->17 Return " +
            "Pop LoadInt32 BranchIfTrue->12 LoadInt32 BranchIfTrue->17 Nop Return",
            Show(Copy(Body(Joined().Op(CilOperation.Pop).Label("start").Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "start")
                .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "end").Op(CilOperation.Nop).Label("end").Return()), new(4, 5), 10)));

    // The second is stored in the copy too, and an argument of the same number is no local.
    [Fact]
    public void ALocalGivenIsAnotherInTheCopy()
    {
        var body = Body(Joined().Local(CilOperation.StoreLocal, 2).Load(2).Local(CilOperation.StoreLocal, 1).Load(1).Op(CilOperation.Pop)
            .Load(0).Op(CilOperation.Pop).Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Op(CilOperation.Pop).Return()) with
        {
            LocalSignatureTypes = [Other, Pair, Other],
            MethodInstance = Method(0x100, "Run", isStatic: true, Pair, Pair),
        };
        var copied = Copy(body, new(4, 5), 14, 0, 2);

        Assert.Equal("StoreLocal:4 LoadLocal:4 StoreLocal:1 LoadLocal:1 Pop LoadLocal:3 Pop LoadArgument:0 Pop",
            string.Join(" ", Show(copied).Split(' ').Skip(5).Take(9)));
        Assert.Equal([Other, Pair, Other, Other, Other], copied.LocalSignatureTypes);
        Assert.Equal(5, copied.Locals.Length);
    }

    // The regions of the run are copied after their originals, and one around it grows.
    [Fact]
    public void RegionsOfTheRunAreCopied()
    {
        var body = Body(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "new").Op(CilOperation.LoadNull)
            .Branch(CilOperation.Branch, "join").Label("new").Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1))).Label("join")
            .Local(CilOperation.StoreLocal, 0).Load(0).Op(CilOperation.Pop).Branch(CilOperation.Leave, "next").Load(0).Op(CilOperation.Pop)
            .Op(CilOperation.EndFinally).Label("next").Branch(CilOperation.Leave, "end").Op(CilOperation.EndFinally).Label("end").Return(),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 7, 3, 10, 3, null, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 13, 14, 1, null, null));

        var copied = Copy(body, new(5, 6), 13);

        Assert.Equal([(14, 3, 17, 3), (7, 3, 10, 3), (1, 20, 21, 1)],
            copied.ExceptionRegions.Select(static region => (region.TryOffset, region.TryLength, region.HandlerOffset, region.HandlerLength)));
    }

    [Fact]
    public void AFilterMovesWithItsRegion()
    {
        var body = Body(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "null")
            .Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1))).Branch(CilOperation.Branch, "join").Label("null")
            .Op(CilOperation.LoadNull).Label("join").Local(CilOperation.StoreLocal, 0).Op(CilOperation.Nop).Branch(CilOperation.Leave, "end").Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 1).Op(CilOperation.EndFilter).Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end").Load(0)
            .Op(CilOperation.Pop).Return(), new CilExceptionRegion(CilExceptionRegionKind.Filter, 6, 2, 11, 2, null, 8));

        Assert.Equal([15, 6], new PathCopier(new ReturnTailReader()).Copy(body, new(3, 5), 13, []).ExceptionRegions.Select(static region => region.FilterOffset!.Value));
    }

    [Fact]
    public void TheReturnsReaderIsRequired() => Assert.Throws<ArgumentNullException>("returnTails", () => new PathCopier(null!));

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>(() => new PathCopier(new ReturnTailReader()).Copy(null!, default, 0, []));
}

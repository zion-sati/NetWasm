// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static Constants.NonNullTestSupport;

public sealed class StoredNullThreaderTests
{
    private static StoredNullThreader Threader() => new(new BranchEntryCounter(), new SharedRegionDecider());

    private static CilMethodBody Code(params (CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Object, Object]).Body;

    private static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}->{target}",
        _ => $"{instruction.Operation}",
    }));

    // x = argument == null ? null : argument; if (x == null) goto end;
    private static (CilOperation, CilOperand?)[] Joining((CilOperation, CilOperand?)[] way, CilOperation test = CilOperation.BranchIfFalse)
    {
        var join = 4 + way.Length;
        return [Arg(0), Branch(CilOperation.BranchIfTrue, 3 + way.Length), .. way, Branch(CilOperation.Branch, join), Arg(0),
            StoreLocal(0), LoadLocal(0), Branch(test, join + 4), Ret(), Ret()];
    }

    [Fact]
    public void NullGoesWhereTheTestSendsIt() =>
        Assert.Equal("LoadArgument:0 BranchIfTrue->5 LoadNull StoreLocal:0 Branch->10 LoadArgument:0 StoreLocal:0 LoadLocal:0 BranchIfFalse->10 Return Return",
            Show(Threader().Rewrite(Code(Joining([Null()])))));

    [Fact]
    public void ATestForAnObjectLetsNullPast() =>
        Assert.Equal("LoadArgument:0 BranchIfTrue->5 LoadNull StoreLocal:0 Branch->9 LoadArgument:0 StoreLocal:0 LoadLocal:0 BranchIfTrue->10 Return Return",
            Show(Threader().Rewrite(Code(Joining([Null()], CilOperation.BranchIfTrue)))));

    // All of it in one protected block: the path stays inside.
    [Fact]
    public void NullGoesOnInsideAProtectedBlock() =>
        Assert.Equal("LoadArgument:0 BranchIfTrue->5 LoadNull StoreLocal:0 Branch->9 LoadArgument:0 StoreLocal:0 LoadLocal:0 BranchIfTrue->10 Return Return",
            Show(Threader().Rewrite(Code(Joining([Null()], CilOperation.BranchIfTrue)) with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 9, 9, 1, null, null)] })));

    [Fact]
    public void NullMayPassThroughALocal() =>
        Assert.Equal("LoadArgument:0 BranchIfTrue->7 LoadNull StoreLocal:1 LoadLocal:1 StoreLocal:0 Branch->12 LoadArgument:0 StoreLocal:0 LoadLocal:0 BranchIfFalse->12 Return Return",
            Show(Threader().Rewrite(Code(Joining([Null(), StoreLocal(1), LoadLocal(1)])))));

    [Theory]
    [InlineData("an object")]
    [InlineData("another local")]
    [InlineData("the local has another way")]
    [InlineData("the store has another way")]
    [InlineData("the branch has another way")]
    [InlineData("goes back")]
    [InlineData("not stored")]
    [InlineData("not loaded")]
    [InlineData("another one loaded")]
    [InlineData("not tested")]
    [InlineData("tested with another")]
    [InlineData("the test goes back")]
    [InlineData("a protected block after the test")]
    [InlineData("the test begins a protected block")]
    [InlineData("the end")]
    [InlineData("no null")]
    public void AnyOtherWayStays(string why)
    {
        var body = why switch
        {
            "an object" => Code([Null(), StoreLocal(1), .. Shifted([Arg(0)])]),
            "another local" => Code(Joining([Null(), StoreLocal(1), LoadLocal(0)])),
            "the local has another way" => Code(Arg(0), Branch(CilOperation.BranchIfTrue, 4), Null(), StoreLocal(1), LoadLocal(1), Branch(CilOperation.Branch, 6),
                StoreLocal(0), LoadLocal(0), Branch(CilOperation.BranchIfFalse, 10), Ret(), Ret()),
            "the store has another way" => Code(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 5), Pop(), Null(), StoreLocal(1), LoadLocal(1), Branch(CilOperation.Branch, 8),
                StoreLocal(0), LoadLocal(0), Branch(CilOperation.BranchIfFalse, 12), Ret(), Ret()),
            "the branch has another way" => Code(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 5), Pop(), Null(), Branch(CilOperation.Branch, 6),
                StoreLocal(0), LoadLocal(0), Branch(CilOperation.BranchIfFalse, 10), Ret(), Ret()),
            "goes back" => Code(Arg(0), StoreLocal(0), LoadLocal(0), Branch(CilOperation.BranchIfFalse, 6), Null(), Branch(CilOperation.Branch, 1), Ret()),
            "not stored" => Code(Null(), Branch(CilOperation.Branch, 2), Pop(), Arg(0), Pop(), Ret()),
            "not loaded" => Code(Null(), Branch(CilOperation.Branch, 2), StoreLocal(0), Null(), Branch(CilOperation.BranchIfFalse, 6), Ret(), Ret()),
            "another one loaded" => Code(Null(), Branch(CilOperation.Branch, 2), StoreLocal(0), LoadLocal(1), Branch(CilOperation.BranchIfFalse, 6), Ret(), Ret()),
            "not tested" => Code(Null(), Branch(CilOperation.Branch, 2), StoreLocal(0), LoadLocal(0), Pop(), Ret()),
            "tested with another" => Code(Null(), Arg(0), Pop(), Null(), Branch(CilOperation.Branch, 5), StoreLocal(0), LoadLocal(0), Branch(CilOperation.BranchIfEqual, 9), Ret(), Ret()),
            "the test goes back" => Code(Arg(0), Pop(), Null(), Branch(CilOperation.Branch, 4), StoreLocal(0), LoadLocal(0), Branch(CilOperation.BranchIfFalse, 0), Ret()),
            "a protected block after the test" => Code(Joining([Null()], CilOperation.BranchIfTrue)) with
            {
                ExceptionRegions = [new(CilExceptionRegionKind.Finally, 8, 1, 9, 1, null, null)],
            },
            "the test begins a protected block" => Code(Joining([Null()], CilOperation.BranchIfTrue)) with
            {
                ExceptionRegions = [new(CilExceptionRegionKind.Finally, 6, 3, 9, 1, null, null)],
            },
            "the end" => Code(Null(), Branch(CilOperation.Branch, 2), StoreLocal(0), Ret()),
            _ => Code(Joining([Arg(0)])),
        };

        Assert.Same(body, Threader().Rewrite(body));
    }

    // The same code two instructions on.
    private static (CilOperation, CilOperand?)[] Shifted((CilOperation, CilOperand?)[] way) =>
        [.. Joining(way).Select(static instruction => instruction.Item2 is CilOperand.BranchTarget { Offset: var target } ? Branch(instruction.Item1, target + 2) : instruction)];

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new StoredNullThreader(null!, new SharedRegionDecider()));
        Assert.Throws<ArgumentNullException>(() => new StoredNullThreader(new BranchEntryCounter(), null!));
        Assert.Throws<ArgumentNullException>(() => Threader().Rewrite(null!));
    }
}

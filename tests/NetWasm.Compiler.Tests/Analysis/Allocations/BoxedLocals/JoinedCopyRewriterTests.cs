// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class JoinedCopyRewriterTests
{
    private static CilMethodBody Rewrite(CilMethodBody body) => new JoinedCopyRewriter(new BranchEntryCounter()).Rewrite(body);

    private static CilMethodBody Joining(params (CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Object, Object, Object]).Body;

    private static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}->{target}",
        _ => $"{instruction.Operation}",
    }));

    [Fact]
    public void TheJoinCopiesWhatEachPathDid() =>
        Assert.Equal("LoadArgument:0 BranchIfFalse->4 LoadNull Branch->5 LoadArgument:0 StoreLocal:1 LoadLocal:1 StoreLocal:2 Return",
            Show(Rewrite(Joining(Arg(0), Branch(CilOperation.BranchIfFalse, 6), Null(), StoreLocal(1), LoadLocal(1), Branch(CilOperation.Branch, 9),
                Arg(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()))));

    [Fact]
    public void AJoinNothingRunsIntoCopiesToo() =>
        Assert.Equal("LoadArgument:0 BranchIfFalse->4 LoadNull Branch->7 LoadArgument:0 Branch->7 Return StoreLocal:1 LoadLocal:1 StoreLocal:2 Return",
            Show(Rewrite(Joining(Arg(0), Branch(CilOperation.BranchIfFalse, 6), Null(), StoreLocal(1), LoadLocal(1), Branch(CilOperation.Branch, 11),
                Arg(0), StoreLocal(1), LoadLocal(1), Branch(CilOperation.Branch, 11), Ret(), StoreLocal(2), Ret()))));

    [Theory]
    [InlineData("one path stores to another local")]
    [InlineData("one path loads another local")]
    [InlineData("each path stores to a local of its own and loads a third")]
    [InlineData("one path only loads")]
    [InlineData("one path only stores")]
    [InlineData("one path runs in without a copy")]
    [InlineData("one path branches in without a copy")]
    [InlineData("one path leaves another way too")]
    [InlineData("a condition leads in beside two copies")]
    [InlineData("the load has another way in")]
    [InlineData("the branch has another way in")]
    [InlineData("the load that runs in has another way")]
    [InlineData("there is one way in")]
    [InlineData("the first instructions branch")]
    public void AnyOtherJoinStays(string why)
    {
        // argument == null ? argument : null, each path with its copy.
        CilMethodBody Copied((CilOperation, CilOperand?)[] first, (CilOperation, CilOperand?)[] second, params (CilOperation, CilOperand?)[] after) =>
            Joining([Arg(0), Branch(CilOperation.BranchIfFalse, 4 + first.Length), Null(), .. first, Branch(CilOperation.Branch, 5 + first.Length + second.Length),
                Arg(0), .. second, StoreLocal(2), .. after, Ret()]);
        var body = why switch
        {
            "one path stores to another local" => Copied([StoreLocal(1), LoadLocal(1)], [StoreLocal(0), LoadLocal(0)]),
            "one path loads another local" => Copied([StoreLocal(1), LoadLocal(0)], [StoreLocal(1), LoadLocal(1)]),
            "each path stores to a local of its own and loads a third" => Copied([StoreLocal(1), LoadLocal(0)], [StoreLocal(2), LoadLocal(0)]),
            "one path only loads" => Copied([StoreLocal(1), LoadLocal(1)], [Pop(), LoadLocal(1)]),
            "one path only stores" => Copied([StoreLocal(1), LoadLocal(1)], [StoreLocal(1), Null()]),
            "one path runs in without a copy" => Copied([StoreLocal(1), LoadLocal(1)], []),
            "one path branches in without a copy" => Copied([], [StoreLocal(1), LoadLocal(1)]),
            "one path leaves another way too" => Joining(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 10), Pop(), Null(), StoreLocal(1), LoadLocal(1),
                Branch(CilOperation.Branch, 10), Null(), Pop(), StoreLocal(2), Ret()),
            "a condition leads in beside two copies" => Joining(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 13), Pop(),
                Arg(0), Branch(CilOperation.BranchIfFalse, 10), Null(), StoreLocal(1), LoadLocal(1), Branch(CilOperation.Branch, 13),
                Arg(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()),
            "the load has another way in" => Copied([StoreLocal(1), LoadLocal(1)], [StoreLocal(1), LoadLocal(1)], Arg(0), Branch(CilOperation.BranchIfTrue, 4)),
            "the branch has another way in" => Copied([StoreLocal(1), LoadLocal(1)], [StoreLocal(1), LoadLocal(1)], Null(), Branch(CilOperation.Branch, 5)),
            "the load that runs in has another way" => Copied([StoreLocal(1), LoadLocal(1)], [StoreLocal(1), LoadLocal(1)], Arg(0), Branch(CilOperation.BranchIfTrue, 8)),
            "there is one way in" => Joining(Null(), StoreLocal(1), LoadLocal(1), Branch(CilOperation.Branch, 5), Ret(), StoreLocal(2), Ret()),
            _ => Joining(Branch(CilOperation.Branch, 1), Branch(CilOperation.Branch, 2), Ret()),
        };

        Assert.Same(body, Rewrite(body));
    }

    // The store makes one type of both; without it an int32 would meet a native int.
    [Fact]
    public void NumbersKeepTheirStores()
    {
        var native = CliTypeIdentity.Primitive("native int", CliValueKind.NativeInt, isValueType: true);
        var body = Body(Method(1, returns: Void, parameters: [Object]),
            [Arg(0), Branch(CilOperation.BranchIfFalse, 6), Int(1), StoreLocal(0), LoadLocal(0), Branch(CilOperation.Branch, 10),
                Int(2), (CilOperation.ConvertNativeInt, null), StoreLocal(0), LoadLocal(0), StoreLocal(1), Ret()], locals: [native, native]).Body;

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new JoinedCopyRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}

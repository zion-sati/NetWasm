// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class PassingLocalRewriterTests
{
    private static CilMethodBody Rewrite(CilMethodBody body) => new PassingLocalRewriter(new NonFallthroughEntryFinder(), new LocalUseReader()).Rewrite(body);

    // Locals 4 and 5 are numbers.
    private static CilMethodBody Passing(params (CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Object, Object, Object, Object, Int32, Int32]).Body;

    private static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}->{target}",
        _ => $"{instruction.Operation}",
    }));

    [Fact]
    public void TheValueGoesToTheSecondLocal() =>
        Assert.Equal("LoadArgument:0 StoreLocal:1 Return", Show(Rewrite(Passing(Arg(0), StoreLocal(0), LoadLocal(0), StoreLocal(1), Ret()))));

    [Fact]
    public void LaterLoadsAreOfTheSecond() =>
        Assert.Equal("LoadArgument:0 StoreLocal:1 LoadLocal:1 Pop LoadLocal:1 Pop LoadNull StoreLocal:1 Return",
            Show(Rewrite(Passing(Arg(0), StoreLocal(0), LoadLocal(0), StoreLocal(1), LoadLocal(0), Pop(), LoadLocal(0), Pop(), Null(), StoreLocal(1), Ret()))));

    // Each of the first three is loaded once more, too.
    [Fact]
    public void ARowOfCopiesLeavesTheLast() =>
        Assert.Equal("LoadArgument:0 StoreLocal:3 LoadLocal:3 Pop LoadLocal:3 Pop LoadLocal:3 Pop Return",
            Show(Rewrite(Passing(Arg(0), StoreLocal(0), LoadLocal(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), LoadLocal(2), StoreLocal(3), LoadLocal(0), Pop(),
                LoadLocal(1), Pop(), LoadLocal(2), Pop(), Ret()))));

    [Theory]
    [InlineData("it is stored twice")]
    [InlineData("it is only loaded")]
    [InlineData("the load has another way in")]
    [InlineData("the copy has another way in")]
    [InlineData("the value goes elsewhere")]
    [InlineData("the value stays on the stack")]
    [InlineData("another local is loaded")]
    [InlineData("it is loaded once the second holds another")]
    [InlineData("it is loaded where another way comes in")]
    [InlineData("it is loaded before")]
    [InlineData("its address is taken")]
    [InlineData("the second's address is taken")]
    [InlineData("it is pinned")]
    [InlineData("the second is pinned")]
    [InlineData("it is a number")]
    public void AnyOtherLocalStays(string why)
    {
        (CilOperation, CilOperand?)[] copy = [Arg(0), StoreLocal(0), LoadLocal(0), StoreLocal(1)];
        (CilOperation, CilOperand?) Address(int local) => (CilOperation.LoadLocalAddress, new CilOperand.Index(local));
        var body = why switch
        {
            "it is stored twice" => Passing([.. copy, Null(), StoreLocal(0), Ret()]),
            "it is only loaded" => Passing(Arg(0), StoreLocal(0), LoadLocal(0), Pop(), Ret()),
            "the load has another way in" => Passing([.. copy, Arg(0), Branch(CilOperation.BranchIfTrue, 2), Ret()]),
            "the copy has another way in" => Passing([.. copy, Null(), Branch(CilOperation.Branch, 3)]),
            "the value goes elsewhere" => Passing(Arg(0), StoreLocal(0), LoadLocal(0), (CilOperation.StoreArgument, new CilOperand.Index(0)), Ret()),
            "the value stays on the stack" => Passing(Arg(0), StoreLocal(0), LoadLocal(0), Null(), StoreLocal(1), Pop(), Ret()),
            "another local is loaded" => Passing(Arg(0), StoreLocal(0), LoadLocal(2), StoreLocal(1), LoadLocal(0), Pop(), Ret()),
            "it is loaded once the second holds another" => Passing([.. copy, Null(), StoreLocal(1), LoadLocal(0), Pop(), Ret()]),
            "it is loaded where another way comes in" => Passing([.. copy, Arg(0), Branch(CilOperation.BranchIfTrue, 6), LoadLocal(0), Pop(), Ret()]),
            "it is loaded before" => Passing([LoadLocal(0), Pop(), .. copy, Ret()]),
            "its address is taken" => Passing([.. copy, Address(0), Pop(), Ret()]),
            "the second's address is taken" => Passing([.. copy, Address(1), Pop(), Ret()]),
            "it is pinned" => Passing([.. copy, Ret()]) with { PinnedLocals = [0] },
            "the second is pinned" => Passing([.. copy, Ret()]) with { PinnedLocals = [1] },
            _ => Passing(Int(3), StoreLocal(4), LoadLocal(4), StoreLocal(5), Ret()),
        };

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PassingLocalRewriter(null!, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new PassingLocalRewriter(new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}

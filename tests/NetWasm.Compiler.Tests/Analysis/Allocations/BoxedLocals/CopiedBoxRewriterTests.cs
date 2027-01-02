// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class CopiedBoxRewriterTests
{
    private static readonly BoxedStructReader Boxes = new(new NullableTypeResolver());

    private static CopiedBoxRewriter Rewriter() => new(Boxes, new NonFallthroughEntryFinder(), new LocalUseReader());

    private static (CilOperation, CilOperand?) Nop() => (CilOperation.Nop, null);

    // Local 0 is the struct.
    private static CilMethodBody Copying(params (CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Pair, Object, Object, Object]).Body;

    private static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop)
        .Select(static instruction => instruction.Operand is CilOperand.Index { Value: var index } ? $"{instruction.Operation}:{index}" : $"{instruction.Operation}"));

    [Fact]
    public void ACopyOfABoxIsTheFirstLocalsToo() =>
        Assert.Equal("LoadLocal:0 Box StoreLocal:1 LoadLocal:1 Pop LoadLocal:1 Pop Return", Show(Rewriter().Rewrite(Copying(
            LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), Nop(), LoadLocal(1), Nop(), StoreLocal(2), LoadLocal(2), Pop(), LoadLocal(1), Pop(), Ret()))));

    [Fact]
    public void ACopyOfTheCopyIsToo() =>
        Assert.Equal("LoadLocal:0 Box StoreLocal:1 LoadLocal:1 Pop LoadLocal:1 Pop Return", Show(Rewriter().Rewrite(Copying(
            LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), LoadLocal(1), StoreLocal(2), LoadLocal(1), StoreLocal(3), LoadLocal(2), Pop(), LoadLocal(3), Pop(), Ret()))));

    [Theory]
    [InlineData("no box")]
    [InlineData("another value")]
    [InlineData("the first is stored again")]
    [InlineData("the copy is stored again")]
    [InlineData("the copy's address is taken")]
    [InlineData("the copy is pinned")]
    [InlineData("copied later")]
    [InlineData("another local copied")]
    [InlineData("another way to the store")]
    [InlineData("another way to the copy")]
    public void AnyOtherCopyStays(string why)
    {
        var box = BoxedLocalFinderTests.Box();
        var body = why switch
        {
            "no box" => Copying(Arg(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()),
            "another value" => Copying(LoadLocal(0), box, Pop(), Arg(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()),
            "the first is stored again" => Copying(LoadLocal(0), box, StoreLocal(1), LoadLocal(1), StoreLocal(2), Null(), StoreLocal(1), Ret()),
            "the copy is stored again" => Copying(LoadLocal(0), box, StoreLocal(1), LoadLocal(1), StoreLocal(2), Null(), StoreLocal(2), Ret()),
            "the copy's address is taken" => Copying(LoadLocal(0), box, StoreLocal(1), LoadLocal(1), StoreLocal(2), (CilOperation.LoadLocalAddress, new CilOperand.Index(2)), Pop(), Ret()),
            "copied later" => Copying(LoadLocal(0), box, StoreLocal(1), Arg(0), Pop(), LoadLocal(1), StoreLocal(2), Ret()),
            "another local copied" => Copying(LoadLocal(0), box, StoreLocal(1), LoadLocal(3), StoreLocal(2), Ret()),
            "another way to the store" => Copying(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 6), Pop(), LoadLocal(0), box, StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()),
            "another way to the copy" => Copying(Arg(0), Branch(CilOperation.BranchIfTrue, 5), LoadLocal(0), box, StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()),
            _ => Copying(LoadLocal(0), box, StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()) with { PinnedLocals = [2] },
        };

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new CopiedBoxRewriter(null!, new NonFallthroughEntryFinder(), new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new CopiedBoxRewriter(Boxes, null!, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new CopiedBoxRewriter(Boxes, new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class BoxStoreRewriterTests
{
    private static readonly BoxedStructReader Boxes = new(new NullableTypeResolver());

    private static BoxStoreRewriter Rewriter() => new(Boxes, new NonFallthroughEntryFinder());

    private static (CilOperation, CilOperand?) Nop() => (CilOperation.Nop, null);

    private static CilMethodBody Storing(params (CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Pair, Object, Object]).Body;

    // Two boxes, and the second has its store already.
    [Fact]
    public void ABoxIsStoredRightWhereItIsMade()
    {
        var body = Storing(LoadLocal(0), BoxedLocalFinderTests.Box(), Nop(), Nop(), StoreLocal(1), LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(2), Ret());
        body = body with { Instructions = body.Instructions.SetItem(4, body.Instructions[4] with { SequencePointOffset = 77 }) };

        var written = Rewriter().Rewrite(body).Instructions;

        Assert.Equal([CilOperation.LoadLocal, CilOperation.Box, CilOperation.StoreLocal, CilOperation.Nop, CilOperation.Nop,
            CilOperation.LoadLocal, CilOperation.Box, CilOperation.StoreLocal, CilOperation.Return], written.Select(static instruction => instruction.Operation));
        Assert.Equal((new CilOperand.Index(1), 77), (written[2].Operand, written[2].LineOffset));
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset), written.Select(static instruction => instruction.Offset));
    }

    [Theory]
    [InlineData("stored at once")]
    [InlineData("not stored")]
    [InlineData("another way to the store")]
    [InlineData("another way between them")]
    [InlineData("a boxed class")]
    public void AnyOtherBoxStays(string why)
    {
        var body = why switch
        {
            "stored at once" => Storing(LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), Ret()),
            "not stored" => Storing(LoadLocal(0), BoxedLocalFinderTests.Box(), Nop(), Pop(), Ret()),
            "another way to the store" => Storing(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 7), Pop(), LoadLocal(0), BoxedLocalFinderTests.Box(), Nop(), StoreLocal(1), Ret()),
            "another way between them" => Storing(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 6), Pop(), LoadLocal(0), BoxedLocalFinderTests.Box(), Nop(), StoreLocal(1), Ret()),
            _ => Storing(Arg(0), BoxedLocalFinderTests.Box(Owner), Nop(), StoreLocal(1), Ret()),
        };

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new BoxStoreRewriter(null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new BoxStoreRewriter(Boxes, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class PassedBoxRewriterTests
{
    private static readonly BoxedStructReader Boxes = new(new NullableTypeResolver());

    private static PassedBoxRewriter Rewriter() => new(Boxes, new NonFallthroughEntryFinder(), new LocalUseReader());

    // Local 0 is the struct, local 1 passes its box or the argument on, and local 2 has it then.
    private static CilMethodBody Passing((CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Pair, Object, Object]).Body;

    [Fact]
    public void ALocalThatOnlyPassesTheBoxOnGoes()
    {
        var body = Rewriter().Rewrite(Passing([Arg(0), Branch(CilOperation.BranchIfFalse, 8),
            LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), LoadLocal(1), StoreLocal(2), Branch(CilOperation.Branch, 12),
            Arg(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()]));

        Assert.Equal([CilOperation.LoadArgument, CilOperation.BranchIfFalse, CilOperation.LoadLocal, CilOperation.Box, CilOperation.StoreLocal,
            CilOperation.Branch, CilOperation.LoadArgument, CilOperation.StoreLocal, CilOperation.Return],
            body.Instructions.Select(static instruction => instruction.Operation).Where(static operation => operation != CilOperation.Nop));
        Assert.All(body.Instructions.Where(static instruction => instruction.Operation == CilOperation.StoreLocal),
            static store => Assert.Equal(new CilOperand.Index(2), store.Operand));
    }

    [Theory]
    [InlineData("loaded once more")]
    [InlineData("stored and not loaded")]
    [InlineData("its address is taken")]
    [InlineData("another way to the load")]
    [InlineData("no box")]
    [InlineData("pinned")]
    public void AnyOtherLocalStays(string why)
    {
        var body = Passing(why switch
        {
            "loaded once more" => [LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), LoadLocal(1), StoreLocal(2), LoadLocal(1), Pop(), Ret()],
            "stored and not loaded" => [LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), LoadLocal(1), StoreLocal(2), Arg(0), StoreLocal(1), Ret()],
            "its address is taken" => [LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), LoadLocal(1), StoreLocal(2),
                (CilOperation.LoadLocalAddress, new CilOperand.Index(1)), Pop(), Ret()],
            "another way to the load" => [Arg(0), Branch(CilOperation.BranchIfFalse, 5), LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()],
            "no box" => [LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(2), Arg(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()],
            _ => [LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()],
        });
        if (why == "pinned") body = body with { PinnedLocals = [1] };

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void ABodyWithNoBoxStays()
    {
        var body = Passing([Arg(0), StoreLocal(1), LoadLocal(1), StoreLocal(2), Ret()]);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PassedBoxRewriter(null!, new NonFallthroughEntryFinder(), new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new PassedBoxRewriter(Boxes, null!, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new PassedBoxRewriter(Boxes, new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class CopyIdiomMatcherTests
{
    private readonly FakeArrayMethods _methods = new();

    private static IdiomSite Site(ImmutableArray<CilInstruction> instructions, int store = CopyStore, CliTypeIdentity? element = null) =>
        new(instructions, FillJump, store, 0, element ?? I4, TenTest(CopyCondition + 2), Facts());

    private static ImmutableArray<CilInstruction> Loading(CliTypeIdentity loaded) =>
        CopyLoop().SetItem(7, CopyLoop()[7] with { Operand = new CilOperand.TypeIdentity(loaded) });

    private IdiomCall? Match(IdiomSite site) =>
        new CopyIdiomMatcher(_methods, new FakeStarts(0), new FakeProver(true)).Match(site);

    [Theory]
    [InlineData(true, "CopyInBounds")]
    [InlineData(false, "Copy")]
    public void CallsTheHelperThatCopiesFromTheCounter(bool proved, string helper)
    {
        var prover = new FakeProver(proved);

        var call = new CopyIdiomMatcher(_methods, new FakeStarts(2), prover).Match(Site(CopyLoop()))!;

        Assert.Equal((helper, I4), Assert.Single(_methods.Resolved));
        Assert.Equal(
            [
                (CilOperation.LoadLocal, new CilOperand.Index(2)), (CilOperation.LoadLocal, new CilOperand.Index(1)),
                (CilOperation.LoadLocal, new CilOperand.Index(0)), Shape(Constant(10)),
                (CilOperation.Call, call.Instructions[4].Operand), (CilOperation.StoreLocal, new CilOperand.Index(0)),
            ],
            Shapes(call.Instructions));
        var asked = Assert.Single(prover.Proved);
        Assert.Equal(2, asked.Start);
        Assert.Equal(
            [new CilOperand.Index(2), new CilOperand.Index(1)], asked.Arrays.Select(array => array.Operand));
    }

    [Fact]
    public void DeclinesABodyThatIsNotOneStoreOfAnElement() => Assert.Null(Match(Site(FillLoop(), FillStore)));

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void DeclinesAnythingElseStored(int wrong)
    {
        var instructions = CopyLoop();
        instructions = instructions.SetItem(wrong, instructions[wrong] with { Operation = CilOperation.Nop });

        Assert.Null(Match(Site(instructions)));
    }

    [Fact]
    public void DeclinesAReferenceElement() => Assert.Null(Match(Site(Loading(Reference))));

    // The elements copied must have the store's stack type and size.
    [Fact]
    public void DeclinesElementsOfAnotherStackType() => Assert.Null(Match(Site(Loading(I8))));

    [Fact]
    public void DeclinesElementsOfAnotherSize() => Assert.Null(Match(Site(Loading(U1))));

    [Fact]
    public void DeclinesElementsOfAnUnknownSize() => Assert.Null(Match(Site(Loading(EnumLike))));

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new CopyIdiomMatcher(null!, new FakeStarts(0), new FakeProver(true)));
        Assert.Throws<ArgumentNullException>(() => new CopyIdiomMatcher(_methods, null!, new FakeProver(true)));
        Assert.Throws<ArgumentNullException>(() => new CopyIdiomMatcher(_methods, new FakeStarts(0), null!));
    }
}

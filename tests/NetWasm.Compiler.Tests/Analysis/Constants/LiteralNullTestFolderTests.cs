// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class LiteralNullTestFolderTests
{
    // pick ? "a" : null, tested as it leaves the join.
    [Theory]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, 0, 1)]
    [InlineData(CilOperation.CompareEqual, 1, 0)]
    public void EachLoadBecomesTheTestsAnswer(CilOperation compare, int forNull, int forLiteral)
    {
        var body = Choice(static code => Text(code), code => code.Op(CilOperation.LoadNull).Op(compare).Return());

        Assert.Equal(
            $"LoadArgument; BranchIfTrue; LoadInt32 {forNull}; Branch; LoadInt32 {forLiteral}; Return", Show(Fold(body)));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ABranchOnTheReferenceTestsTheAnswer(CilOperation branch)
    {
        var body = Choice(static code => Text(code), code => code.Branch(branch, "taken")
            .Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(7)).Return()
            .Label("taken").Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(8)).Return());

        Assert.Equal(
            $"LoadArgument; BranchIfTrue; LoadInt32 0; Branch; LoadInt32 1; {branch}; LoadInt32 7; Return; LoadInt32 8; Return",
            Show(Fold(body)));
    }

    // An inlined method's return goes through a branch of its own.
    [Fact]
    public void ALoadIsFoundThroughBlocksThatOnlyBranch()
    {
        var body = LoopFixture.Body(Text(new CilBuilder()
                .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "text")
                .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "returned")
                .Label("text")).Branch(CilOperation.Branch, "returned")
            .Label("test").Op(CilOperation.LoadNull).Op(CilOperation.CompareGreaterThanUnsigned).Return()
            .Label("returned").Branch(CilOperation.Branch, "test"));

        Assert.Equal(
            "LoadArgument; BranchIfTrue; LoadInt32 0; Branch; LoadInt32 1; Branch; Return; Branch", Show(Fold(body)));
    }

    // A loop's own next value reaches its test too.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryPathCountsWithTheBlocksOwn(bool literal)
    {
        var code = Text(new CilBuilder())
            .Label("test").Op(CilOperation.LoadNull).Op(CilOperation.CompareGreaterThanUnsigned).Local(CilOperation.StoreLocal, 0);
        code = literal ? Text(code) : code.Op(CilOperation.LoadArgument, new CilOperand.Index(0));
        var body = LoopFixture.Body(code.Branch(CilOperation.Branch, "test"));

        var folded = Fold(body);

        if (literal) Assert.Equal("LoadInt32 1; StoreLocal; LoadInt32 1; Branch", Show(folded));
        else Assert.Same(body, folded);
    }

    // A path that brings another reference, or a copy something else reads, keeps the test and the literal.
    [Fact]
    public void AnUnknownPathKeepsTheTest()
    {
        Same(Choice(static code => code.Op(CilOperation.LoadLocal, new CilOperand.Index(0)),
            static code => Text(code.Op(CilOperation.LoadNull).Op(CilOperation.CompareEqual).Op(CilOperation.Pop)).Op(CilOperation.Pop)
                .Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)).Return()));
        Same(LoopFixture.Body(Text(new CilBuilder()).Op(CilOperation.Duplicate).Branch(CilOperation.BranchIfTrue, "test")
            .Op(CilOperation.Pop).Op(CilOperation.LoadNull)
            .Label("test").Op(CilOperation.LoadNull).Op(CilOperation.CompareEqual).Return()));
    }

    [Fact]
    public void ABodyWithoutSuchATestIsUnchanged()
    {
        // No literal at all, only null at the join, and a literal that something reads.
        Same(Choice(static code => code.Op(CilOperation.LoadNull),
            static code => code.Op(CilOperation.LoadNull).Op(CilOperation.CompareEqual).Return()));
        Same(Choice(static code => code.Op(CilOperation.LoadNull),
            static code => Text(code.Op(CilOperation.LoadNull).Op(CilOperation.CompareEqual)).Op(CilOperation.Pop).Return()));
        Same(Choice(static code => Text(code),
            static code => code.Op(CilOperation.Pop).Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)).Return()));
    }

    // The first block has no path into it to follow.
    [Fact]
    public void AMethodThatStartsWithABranchIsUnchanged() =>
        Same(LoopFixture.Body(Text(new CilBuilder().Branch(CilOperation.Branch, "test")
            .Label("test").Op(CilOperation.LoadNull).Op(CilOperation.CompareEqual).Op(CilOperation.Pop)).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)).Return()));

    [Fact]
    public void AProvenBodyIsUnchanged()
    {
        var body = Choice(static code => Text(code), static code => code.Op(CilOperation.LoadNull).Op(CilOperation.CompareEqual).Return());

        Same(body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, []) });
        Same(body with { IntegerCheckProof = new(body.Instructions, [], []) });
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new LiteralNullTestFolder(null!));
        Assert.Throws<ArgumentNullException>(() => Fold(null!));
    }

    // if (argument) load(); else null; then rest() with the reference on the stack.
    private static CilMethodBody Choice(Func<CilBuilder, CilBuilder> load, Func<CilBuilder, CilBuilder> rest) =>
        LoopFixture.Body(rest(load(new CilBuilder()
                .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "load")
                .Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "join")
                .Label("load"))
            .Label("join")));

    private static CilBuilder Text(CilBuilder code) => code.Op(CilOperation.LoadString, new CilOperand.UserString("a"));

    private static void Same(CilMethodBody body) => Assert.Same(body, Fold(body));

    private static CilMethodBody Fold(CilMethodBody body) =>
        new LiteralNullTestFolder(new ControlFlowGraphBuilderFactory().Create()).Rewrite(body);

    private static string Show(CilMethodBody body) => string.Join("; ", body.Instructions.Select(static instruction =>
        instruction.Operand is CilOperand.ConstantI4 { Value: var value } ? $"{instruction.Operation} {value}" : $"{instruction.Operation}"));
}

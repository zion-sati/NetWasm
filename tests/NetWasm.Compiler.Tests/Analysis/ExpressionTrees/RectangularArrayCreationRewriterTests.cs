// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// RectangularArrayFactory.Create<T[,]>(lengths) of the method's own argument is newobj T[,] of each length.
public sealed class RectangularArrayCreationRewriterTests
{
    private static readonly MethodSignatureModel None = MethodSignatureModel.Create(CliValueKind.ManagedReference);
    private static readonly DeclaredTypeFixture Factory = new("System.Linq.Expressions.Interpreter", "RectangularArrayFactory",
        ("Create", true, None), ("Other", true, None));
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Cube = CliTypeIdentity.Array(Int, 3);

    [Fact]
    public void TheArrayIsCreatedFromEachLength()
    {
        var rewritten = Rewriter(Factory).Rewrite(Creation(Factory.Instance(0, Cube)));

        Assert.Equal(
        [
            CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.LoadArrayElement,
            CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.LoadArrayElement,
            CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.LoadArrayElement,
            CilOperation.NewRectangularArray, CilOperation.Return,
        ], rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal([0, 1, 2], rewritten.Instructions.Select(instruction => instruction.Operand).OfType<CilOperand.ConstantI4>().Select(index => index.Value));
        Assert.Equal(new CilOperand.TypeIdentity(Cube), rewritten.Instructions[9].Operand);
        Assert.Equal(new CilOperand.Index(1), rewritten.Instructions[6].Operand);
        Assert.Equal(Enumerable.Range(0, 11), rewritten.Instructions.Select(instruction => instruction.Offset));
        Assert.Equal(4, rewritten.MaxStack);
    }

    [Fact]
    public void AnyOtherMethodStays()
    {
        var other = new DeclaredTypeFixture("Fixture", "RectangularArrayFactory", ("Create", true, None));
        AssertStays(Factory, Creation(Factory.Instance(1, Cube)));
        AssertStays(Factory, Creation(Factory.Instance(0, Int)));
        AssertStays(Factory, Creation(Factory.Instance(0)));
        AssertStays(other, Creation(other.Instance(0, Cube)));
        var creation = Creation(Factory.Instance(0, Cube));
        AssertStays(Factory, creation with { Instructions = creation.Instructions.SetItem(0, Instruction(0, CilOperation.LoadNull)) });
        AssertStays(Factory, creation with { Instructions = creation.Instructions.SetItem(1, Instruction(1, CilOperation.LoadNull)) });
        AssertStays(Factory, creation with { Instructions = creation.Instructions.Add(Instruction(3, CilOperation.Return)) });
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        Assert.Throws<ArgumentNullException>("calledMethods", () => new RectangularArrayCreationRewriter(null!, Factory));
        Assert.Throws<ArgumentNullException>("symbols", () => new RectangularArrayCreationRewriter(Factory, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(Factory).Rewrite(null!));
    }

    private static void AssertStays(DeclaredTypeFixture factory, CilMethodBody body) => Assert.Same(body, Rewriter(factory).Rewrite(body));

    private static RectangularArrayCreationRewriter Rewriter(DeclaredTypeFixture factory) => new(factory, factory);

    private static CilMethodBody Creation(MethodInstanceModel method) => Body(
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(1)),
        Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(method)),
        Instruction(2, CilOperation.Return));
}

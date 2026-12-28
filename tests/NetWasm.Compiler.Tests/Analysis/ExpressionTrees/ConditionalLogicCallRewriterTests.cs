// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// Expression.AndAlso(a, b, &) of a type with its own true and false operators calls ConditionalLogicOperators.AndAlso of that type.
public sealed class ConditionalLogicCallRewriterTests
{
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly MethodSignatureModel Two = new(Reference, [Reference, Reference]);
    private static readonly MethodSignatureModel Three = new(Reference, [Reference, Reference, Reference]);
    private static readonly DeclaredTypeFixture Factories = new("System.Linq.Expressions", "Expression",
        ("AndAlso", true, Three), ("OrElse", true, Three), ("AndAlso", true, Two), ("And", true, Three));
    private static readonly DeclaredTypeFixture Operators = new("System.Linq.Expressions", "ConditionalLogicOperators",
        ("AndAlso", true, Three), ("OrElse", true, Three), ("Find", true, Two));
    private static readonly TypedTreeMethodResolver Helpers = new(Operators, Operators, Operators, Operators);
    private static readonly DeclaredTypeFixture Tri = new("Fixture", "Tri", ("op_BitwiseAnd", true, Two));

    [Theory]
    [InlineData(0, "AndAlso")]
    [InlineData(1, "OrElse")]
    public void TheFactoryCallTakesTheOperatorsType(int factory, string name)
    {
        var body = Tree(Factories, factory);

        var rewritten = Rewriter(new Known(Tri.Instance(0))).Rewrite(body);

        Assert.Equal(body.Instructions[0], rewritten.Instructions[0]);
        var called = Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[1].Operand).Value;
        Assert.Equal((name, Operators.Identity), (called.Definition.Name, called.DeclaringType));
        Assert.Equal([Tri.Identity], called.MethodArguments.AsEnumerable());
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        var known = new Known(Tri.Instance(0));
        AssertStays(known, Tree(Factories, 2));
        AssertStays(known, Tree(Factories, 3));
        var other = new DeclaredTypeFixture("Fixture", "Expression", ("AndAlso", true, Three));
        AssertStays(known, Tree(other, 0), other);
        AssertStays(known, Body(Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Return)));
        AssertStays(new Known(null), Tree(Factories, 0));
        AssertStays(new Known(Tri.Instance(0)) { HasTrue = false }, Tree(Factories, 0));
        AssertStays(new Known(Tri.Instance(0)) { HasFalse = false }, Tree(Factories, 0));
        AssertStays(new Known(Tri.Instance(0) with { DeclaringType = CliTypeIdentity.GenericInstantiation(Tri.Identity, [CliTypeIdentity.GenericParameter(false, 0)]) }),
            Tree(Factories, 0));
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        var known = new Known(null);
        Assert.Throws<ArgumentNullException>("calledMethods", () => new ConditionalLogicCallRewriter(null!, known, known, Helpers, Factories));
        Assert.Throws<ArgumentNullException>("treeMethods", () => new ConditionalLogicCallRewriter(Factories, null!, known, Helpers, Factories));
        Assert.Throws<ArgumentNullException>("operators", () => new ConditionalLogicCallRewriter(Factories, known, null!, Helpers, Factories));
        Assert.Throws<ArgumentNullException>("typedMethods", () => new ConditionalLogicCallRewriter(Factories, known, known, null!, Factories));
        Assert.Throws<ArgumentNullException>("symbols", () => new ConditionalLogicCallRewriter(Factories, known, known, Helpers, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(known).Rewrite(null!));
    }

    private static void AssertStays(Known known, CilMethodBody body, DeclaredTypeFixture? factories = null) =>
        Assert.Same(body, Rewriter(known, factories).Rewrite(body));

    private static CilMethodBody Tree(DeclaredTypeFixture factories, int factory) => Body(
        Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(factories.Instance(factory))));

    private static ConditionalLogicCallRewriter Rewriter(Known known, DeclaredTypeFixture? factories = null) =>
        new(Factories, known, known, Helpers, factories ?? Factories);

    private sealed class Known(MethodInstanceModel? method) : ITreeMethodReader, IBooleanOperatorResolver
    {
        public bool HasTrue { get; init; } = true;

        public bool HasFalse { get; init; } = true;

        public MethodInstanceModel? Read(ImmutableArray<CilInstruction> instructions, int index)
        {
            Assert.Equal(1, index);
            return method;
        }

        public MethodInstanceModel? Resolve(CliTypeIdentity type, bool isTrue)
        {
            Assert.Equal(Tri.Identity, type);
            return (isTrue ? HasTrue : HasFalse) ? Tri.Instance(0) : null;
        }
    }
}

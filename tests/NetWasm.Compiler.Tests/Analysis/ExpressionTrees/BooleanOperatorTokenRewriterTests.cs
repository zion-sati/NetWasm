// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// ConditionalLogicOperators.TrueOperatorHandle<T>() and FalseOperatorHandle<T>() are the tokens of T's operators.
public sealed class BooleanOperatorTokenRewriterTests
{
    private static readonly MethodSignatureModel None = MethodSignatureModel.Create(CliValueKind.NativeInt);
    private static readonly DeclaredTypeFixture Operators = new("System.Linq.Expressions", "ConditionalLogicOperators",
        ("TrueOperatorHandle", true, None), ("FalseOperatorHandle", true, None), ("Find", true, None));
    private static readonly DeclaredTypeFixture Tri = new("Fixture", "Tri", ("op_True", true, None), ("op_False", true, None));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AHandleIsTheOperatorsToken(int handle)
    {
        var rewritten = Rewriter(Operators).Rewrite(Calling(Operators.Instance(handle, Tri.Identity))).Instructions[0];

        Assert.Equal(CilOperation.LoadMethodToken, rewritten.Operation);
        Assert.Equal(Tri.Instance(handle).Definition, Assert.IsType<CilOperand.MethodInstance>(rewritten.Operand).Value.Definition);
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        var other = new DeclaredTypeFixture("Fixture", "ConditionalLogicOperators", ("TrueOperatorHandle", true, None));
        AssertStays(Operators, Calling(Operators.Instance(2, Tri.Identity)));
        AssertStays(Operators, Calling(Operators.Instance(0)));
        AssertStays(Operators, Calling(Operators.Instance(0, CliTypeIdentity.GenericParameter(method: true, 0))));
        AssertStays(other, Calling(other.Instance(0, Tri.Identity)));
        AssertStays(Operators, Body(Instruction(0, CilOperation.LoadMethodToken, new CilOperand.MethodInstance(Operators.Instance(0, Tri.Identity)))));
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        Assert.Throws<ArgumentNullException>("calledMethods", () => new BooleanOperatorTokenRewriter(null!, new Resolver(), Operators));
        Assert.Throws<ArgumentNullException>("operators", () => new BooleanOperatorTokenRewriter(Operators, null!, Operators));
        Assert.Throws<ArgumentNullException>("symbols", () => new BooleanOperatorTokenRewriter(Operators, new Resolver(), null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(Operators).Rewrite(null!));
    }

    private static void AssertStays(DeclaredTypeFixture type, CilMethodBody body) => Assert.Same(body, Rewriter(type).Rewrite(body));

    private static CilMethodBody Calling(MethodInstanceModel method) =>
        Body(Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(method)), Instruction(1, CilOperation.Return));

    private static BooleanOperatorTokenRewriter Rewriter(DeclaredTypeFixture type) => new(type, new Resolver(), type);

    private sealed class Resolver : IBooleanOperatorResolver
    {
        public MethodInstanceModel? Resolve(CliTypeIdentity type, bool isTrue)
        {
            Assert.Equal(Tri.Identity, type);
            return Tri.Instance(isTrue ? 0 : 1);
        }
    }
}

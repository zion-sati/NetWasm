// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// The token of a delegate type's Invoke in a tree is InvokedDelegates.Method<TDelegate>().
public sealed class DelegateInvokeTokenRewriterTests
{
    private static readonly InvokedDelegatesFixture Fixture = new(MethodSignatureModel.Create(CliValueKind.Void));
    private static readonly TreeMethodTokenWriter Writer = new();
    private static readonly CliTypeIdentity Handler = Fixture.Handler.Identity;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTokenBecomesACall(bool withDeclaringType)
    {
        var body = Tree(withDeclaringType);

        var rewritten = Rewriter(Handler).Rewrite(body).Instructions;

        Assert.Equal(CilOperation.LoadNull, rewritten[0].Operation);
        var called = InvokedDelegatesFixture.Called(rewritten[1]);
        Assert.Equal("Method", called.Name);
        Assert.Equal([Handler], called.Arguments.AsEnumerable());
        Assert.All(rewritten[2..^1], instruction => Assert.Equal((CilOperation.Nop, new CilOperand.None()), (instruction.Operation, instruction.Operand)));
        Assert.Equal(CilOperation.Return, rewritten[^1].Operation);
        Assert.Equal(body.Instructions.Select(instruction => instruction.Offset), rewritten.Select(instruction => instruction.Offset));
    }

    [Fact]
    public void AnyOtherMethodStays()
    {
        AssertStays(Handler, Tree(withDeclaringType: false), DelegateMethodKind.Constructor);
        AssertStays(CliTypeIdentity.GenericInstantiation(Handler, [CliTypeIdentity.GenericParameter(method: true, 0)]), Tree(withDeclaringType: false));
        AssertStays(null, Tree(withDeclaringType: false));
        AssertStays(Handler, Body(Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Return)));
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        var tree = new Token(Handler, DelegateMethodKind.Invoke);
        Assert.Throws<ArgumentNullException>("treeMethods", () => new DelegateInvokeTokenRewriter(null!, tree, Fixture, Writer));
        Assert.Throws<ArgumentNullException>("delegateMethods", () => new DelegateInvokeTokenRewriter(tree, null!, Fixture, Writer));
        Assert.Throws<ArgumentNullException>("typedMethods", () => new DelegateInvokeTokenRewriter(tree, tree, null!, Writer));
        Assert.Throws<ArgumentNullException>("tokens", () => new DelegateInvokeTokenRewriter(tree, tree, Fixture, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(Handler).Rewrite(null!));
    }

    private static void AssertStays(CliTypeIdentity? declaringType, CilMethodBody body, DelegateMethodKind kind = DelegateMethodKind.Invoke) =>
        Assert.Same(body, Rewriter(declaringType, kind).Rewrite(body));

    private static DelegateInvokeTokenRewriter Rewriter(CliTypeIdentity? declaringType, DelegateMethodKind kind = DelegateMethodKind.Invoke)
    {
        var tree = new Token(declaringType, kind);
        return new(tree, tree, Fixture, Writer);
    }

    private static CilMethodBody Tree(bool withDeclaringType) => Body(
    [
        Instruction(0, CilOperation.LoadNull),
        Instruction(1, CilOperation.LoadMethodToken),
        .. withDeclaringType ? [Instruction(2, CilOperation.LoadTypeToken)] : Array.Empty<CilInstruction>(),
        Instruction(3, CilOperation.Call),
        Instruction(4, CilOperation.CastClass),
        Instruction(5, CilOperation.Return),
    ]);

    // The method the instruction before a tree's factory names, and what it is of its type.
    private sealed class Token(CliTypeIdentity? declaringType, DelegateMethodKind kind) : ITreeMethodReader, IDelegateMethodClassifier
    {
        public MethodInstanceModel? Read(ImmutableArray<CilInstruction> instructions, int index)
        {
            Assert.Equal(CilOperation.CastClass, instructions[index - 1].Operation);
            return declaringType is null ? null : Fixture.Handler.Instance(0) with { DeclaringType = declaringType };
        }

        public DelegateMethodKind Classify(MethodInstanceModel method) => kind;
    }
}

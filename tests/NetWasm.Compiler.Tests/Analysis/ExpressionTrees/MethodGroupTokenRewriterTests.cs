// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// The token of MethodInfo.CreateDelegate in a call that names a delegate type is MethodGroups.CreateDelegate<TDelegate>().
public sealed class MethodGroupTokenRewriterTests
{
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly MethodSignatureModel One = new(Reference, [Reference]);
    private static readonly MethodSignatureModel Two = new(Reference, [Reference, Reference]);
    private static readonly InvokedDelegatesFixture Fixture = new(MethodSignatureModel.Create(CliValueKind.Void));
    private static readonly CliTypeIdentity Handler = Fixture.Handler.Identity;
    private static readonly DeclaredTypeFixture MethodInfo = new("System.Reflection", "MethodInfo",
        ("CreateDelegate", false, Two), ("CreateDelegate", false, One), ("Other", false, Two));
    private static readonly DeclaredTypeFixture Groups = new("System.Linq.Expressions", "MethodGroups", ("CreateDelegate", true, One));
    private static readonly TypedTreeMethodResolver Helpers = new(Groups, Groups, Groups, Groups);
    private static readonly TreeMethodTokenWriter Writer = new();

    [Fact]
    public void TheTokenCallsForItsDelegateType()
    {
        var body = Tree();

        var rewritten = Rewriter(new(MethodInfo.Instance(0)), MethodInfo).Rewrite(body).Instructions;

        var called = InvokedDelegatesFixture.Called(rewritten[0]);
        Assert.Equal("CreateDelegate", called.Name);
        Assert.Equal([Handler], called.Arguments.AsEnumerable());
        Assert.Equal([CilOperation.Nop, CilOperation.Nop], rewritten[1..3].Select(instruction => instruction.Operation));
        Assert.Equal(body.Instructions[3..], rewritten[3..]);
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        AssertStays(Tree(), null);
        AssertStays(Tree(), MethodInfo.Instance(1));
        AssertStays(Tree(), MethodInfo.Instance(2));
        var other = new DeclaredTypeFixture("Fixture", "MethodInfo", ("CreateDelegate", false, Two));
        AssertStays(Tree(), other.Instance(0), other);
        AssertStays(Tree(MethodInfo.Identity), MethodInfo.Instance(0));
        AssertStays(Tree(CliTypeIdentity.GenericInstantiation(Handler, [CliTypeIdentity.GenericParameter(method: true, 0)])), MethodInfo.Instance(0));
        var tree = Tree();
        AssertStays(tree with { Instructions = tree.Instructions[..^2] }, MethodInfo.Instance(0));
        AssertStays(tree with { Instructions = tree.Instructions.SetItem(3, Constant(3, 3)) }, MethodInfo.Instance(0));
        AssertStays(tree with { Instructions = tree.Instructions.SetItem(6, Constant(6, 1)) }, MethodInfo.Instance(0));
        foreach (var index in (int[])[2, 3, 4, 5, 6, 7])
        {
            AssertStays(tree with { Instructions = tree.Instructions.SetItem(index, Instruction(index, CilOperation.LoadNull)) }, MethodInfo.Instance(0));
        }
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        var token = new Token(null);
        Assert.Throws<ArgumentNullException>("treeMethods", () => new MethodGroupTokenRewriter(null!, Fixture, Helpers, Writer, MethodInfo));
        Assert.Throws<ArgumentNullException>("invokes", () => new MethodGroupTokenRewriter(token, null!, Helpers, Writer, MethodInfo));
        Assert.Throws<ArgumentNullException>("typedMethods", () => new MethodGroupTokenRewriter(token, Fixture, null!, Writer, MethodInfo));
        Assert.Throws<ArgumentNullException>("tokens", () => new MethodGroupTokenRewriter(token, Fixture, Helpers, null!, MethodInfo));
        Assert.Throws<ArgumentNullException>("symbols", () => new MethodGroupTokenRewriter(token, Fixture, Helpers, Writer, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(token, MethodInfo).Rewrite(null!));
        Assert.Throws<ArgumentNullException>("instructions", () => Writer.Write(null!, 0, MethodInfo.Instance(0)));
        Assert.Throws<ArgumentNullException>("call", () => Writer.Write(Tree().Instructions.ToBuilder(), 2, null!));
    }

    private static void AssertStays(CilMethodBody body, MethodInstanceModel? method, DeclaredTypeFixture? symbols = null) =>
        Assert.Same(body, Rewriter(new(method), symbols ?? MethodInfo).Rewrite(body));

    private static MethodGroupTokenRewriter Rewriter(Token token, DeclaredTypeFixture symbols) => new(token, Fixture, Helpers, Writer, symbols);

    // The method's token, then new Expression[2] { typeof(type) ... }.
    private static CilMethodBody Tree(CliTypeIdentity? type = null) => Body(
        Instruction(0, CilOperation.LoadMethodToken),
        Instruction(1, CilOperation.Call),
        Instruction(2, CilOperation.CastClass),
        Constant(3, 2),
        Instruction(4, CilOperation.NewArray),
        Instruction(5, CilOperation.Duplicate),
        Constant(6, 0),
        Instruction(7, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type ?? Handler)),
        Instruction(8, CilOperation.Return));

    private static CilInstruction Constant(int offset, int value) => Instruction(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private sealed class Token(MethodInstanceModel? method) : ITreeMethodReader
    {
        public MethodInstanceModel? Read(ImmutableArray<CilInstruction> instructions, int index)
        {
            Assert.Equal(3, index);
            return method;
        }
    }
}

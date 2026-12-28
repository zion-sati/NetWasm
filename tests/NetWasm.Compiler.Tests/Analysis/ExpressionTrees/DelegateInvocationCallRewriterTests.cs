// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;
using static NetWasm.Compiler.Tests.Analysis.ExpressionTrees.TreeCodeFixture;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// Expression.Invoke(node, arguments) of a node whose delegate type is known calls InvokedDelegates.Invoke<TDelegate>.
public sealed class DelegateInvocationCallRewriterTests
{
    private static readonly InvokedDelegatesFixture Fixture = new(MethodSignatureModel.Create(CliValueKind.Void));
    private static readonly CliTypeIdentity Handler = Fixture.Handler.Identity;
    private static readonly MethodInstanceModel Invoke = Method("Invoke", Node, Node, CliTypeIdentity.SzArray(Node));

    [Fact]
    public void ADelegateIsInvokedByItsType()
    {
        var code = Invocation();
        var body = code.Body;

        var rewritten = Rewriter(code, Handler).Rewrite(body);

        Assert.Equal(body.Instructions[..^1], rewritten.Instructions[..^1]);
        var called = InvokedDelegatesFixture.Called(rewritten.Instructions[^1]);
        Assert.Equal("Invoke", called.Name);
        Assert.Equal([Handler], called.Arguments.AsEnumerable());
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        AssertStays(Invocation(), null);
        AssertStays(Invocation(), HandlerCode.Int);
        AssertStays(Invocation().Unreached(), Handler);
        AssertStays(Invocation(Method("Call", Node, Node, CliTypeIdentity.SzArray(Node))), Handler);
        AssertStays(Invocation(Method("Invoke", Node, Node, Node)), Handler);
        AssertStays(Invocation(Method("Invoke", SystemType, Node, CliTypeIdentity.SzArray(Node))), Handler);
        AssertStays(new HandlerCode().Argument().Merged().Argument().Call(Invoke, pops: 2, pushes: 1), Handler);
        AssertStays(new HandlerCode().Argument().Argument().Add(CilOperation.LoadFunction, new CilOperand.MethodInstance(Invoke)), Handler);
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        var a = new TreeCodeFixture(new());
        var s = new SoleStoreFinder();
        var c = new OperandMethods();
        var t = new Types(Handler);
        Assert.Throws<ArgumentNullException>("graphs", () => new DelegateInvocationCallRewriter(null!, a, a, s, c, t, Fixture, Fixture, a));
        Assert.Throws<ArgumentNullException>("stacks", () => new DelegateInvocationCallRewriter(a, null!, a, s, c, t, Fixture, Fixture, a));
        Assert.Throws<ArgumentNullException>("origins", () => new DelegateInvocationCallRewriter(a, a, null!, s, c, t, Fixture, Fixture, a));
        Assert.Throws<ArgumentNullException>("soleStores", () => new DelegateInvocationCallRewriter(a, a, a, null!, c, t, Fixture, Fixture, a));
        Assert.Throws<ArgumentNullException>("calledMethods", () => new DelegateInvocationCallRewriter(a, a, a, s, null!, t, Fixture, Fixture, a));
        Assert.Throws<ArgumentNullException>("nodeTypes", () => new DelegateInvocationCallRewriter(a, a, a, s, c, null!, Fixture, Fixture, a));
        Assert.Throws<ArgumentNullException>("invokes", () => new DelegateInvocationCallRewriter(a, a, a, s, c, t, null!, Fixture, a));
        Assert.Throws<ArgumentNullException>("typedMethods", () => new DelegateInvocationCallRewriter(a, a, a, s, c, t, Fixture, null!, a));
        Assert.Throws<ArgumentNullException>("symbols", () => new DelegateInvocationCallRewriter(a, a, a, s, c, t, Fixture, Fixture, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(new(), Handler).Rewrite(null!));
    }

    private static void AssertStays(HandlerCode code, CliTypeIdentity? type)
    {
        var body = code.Body;
        Assert.Same(body, Rewriter(code, type).Rewrite(body));
    }

    // The node, its arguments, then the call.
    private static HandlerCode Invocation(MethodInstanceModel? call = null) =>
        new HandlerCode().Argument().Null().Call(call ?? Invoke, pops: 2, pushes: 1);

    private static DelegateInvocationCallRewriter Rewriter(HandlerCode code, CliTypeIdentity? type)
    {
        var analyses = new TreeCodeFixture(code);
        return new(analyses, analyses, analyses, new SoleStoreFinder(), new OperandMethods(), new Types(type), Fixture, Fixture, analyses);
    }

    // Every node has the type, or none. The node is the body's first instruction.
    private sealed class Types(CliTypeIdentity? type) : ITreeNodeTypeReader
    {
        public CliTypeIdentity? Read(TreeCode code, int instruction)
        {
            Assert.Equal(0, instruction);
            return type;
        }
    }
}

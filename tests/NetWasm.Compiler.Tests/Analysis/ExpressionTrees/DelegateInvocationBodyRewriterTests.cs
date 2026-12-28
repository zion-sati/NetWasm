// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// InvokedDelegates.Run<TDelegate>(target, arguments) calls TDelegate's Invoke with each argument, and boxes its result.
public sealed class DelegateInvocationBodyRewriterTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Nothing = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedAddress);

    [Fact]
    public void EachArgumentIsUnboxedForTheCall()
    {
        var fixture = Fixture(Int, Int, Text);

        var rewritten = Rewriter(fixture).Rewrite(Calling(fixture));

        CilOperation[] argument = [CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.LoadArrayElementReference, CilOperation.UnboxAny];
        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.CastClass, .. argument, .. argument, CilOperation.CallVirtual, CilOperation.Box, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal([0, 1, 1], rewritten.Instructions.Select(instruction => instruction.Operand).OfType<CilOperand.Index>().Select(index => index.Value));
        Assert.Equal([0, 1], rewritten.Instructions.Select(instruction => instruction.Operand).OfType<CilOperand.ConstantI4>().Select(index => index.Value));
        Assert.Equal([fixture.Handler.Identity, Int, Text, Int],
            rewritten.Instructions.Select(instruction => instruction.Operand).OfType<CilOperand.TypeIdentity>().Select(type => type.Value));
        Assert.Equal(fixture.Handler.Instance(0), Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[10].Operand).Value);
        Assert.Equal(Enumerable.Range(0, 13), rewritten.Instructions.Select(instruction => instruction.Offset));
        Assert.Equal(4, rewritten.MaxStack);
    }

    [Fact]
    public void AReferenceIsTheResultItselfAndNothingIsNull()
    {
        var text = Fixture(Text);
        var nothing = Fixture(Nothing);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.CastClass, CilOperation.CallVirtual, CilOperation.Return],
            Rewriter(text).Rewrite(Calling(text)).Instructions.Select(instruction => instruction.Operation));
        Assert.Equal([CilOperation.LoadArgument, CilOperation.CastClass, CilOperation.CallVirtual, CilOperation.LoadNull, CilOperation.Return],
            Rewriter(nothing).Rewrite(Calling(nothing)).Instructions.Select(instruction => instruction.Operation));
    }

    [Fact]
    public void WhatAnArrayCannotHoldThrows()
    {
        AssertThrows(Fixture(Int, Reference));
        AssertThrows(Fixture(Reference, Int));
        AssertThrows(Fixture(Int), Int);
    }

    [Fact]
    public void AnyOtherMethodStays()
    {
        var fixture = Fixture(Int);
        var handler = fixture.Handler.Identity;
        AssertStays(Calling(fixture, fixture.Helper("Other", handler)));
        AssertStays(Calling(fixture, fixture.Helper("RunInvoke")));
        AssertStays(Calling(fixture, fixture.Helper("RunInvoke", CliTypeIdentity.GenericParameter(method: true, 0))));
        var body = Calling(fixture);
        for (var index = 0; index < 4; index++)
        {
            AssertStays(body with { Instructions = body.Instructions.SetItem(index, Instruction(index, CilOperation.LoadNull)) });
        }
        AssertStays(body with { Instructions = body.Instructions.Add(Instruction(4, CilOperation.Return)) });
        var other = new DeclaredTypeFixture("Fixture", "InvokedDelegates", ("RunInvoke", true, MethodSignatureModel.Create(CliValueKind.Void)));
        var elsewhere = Calling(fixture, other.Instance(0, handler));
        Assert.Same(elsewhere, new DelegateInvocationBodyRewriter(other, fixture, new Values(), fixture, other).Rewrite(elsewhere));

        void AssertStays(CilMethodBody stays) => Assert.Same(stays, Rewriter(fixture).Rewrite(stays));
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        var f = Fixture(Int);
        var h = f.Helpers;
        Assert.Throws<ArgumentNullException>("calledMethods", () => new DelegateInvocationBodyRewriter(null!, f, new Values(), f, h));
        Assert.Throws<ArgumentNullException>("invokes", () => new DelegateInvocationBodyRewriter(h, null!, new Values(), f, h));
        Assert.Throws<ArgumentNullException>("values", () => new DelegateInvocationBodyRewriter(h, f, null!, f, h));
        Assert.Throws<ArgumentNullException>("typedMethods", () => new DelegateInvocationBodyRewriter(h, f, new Values(), null!, h));
        Assert.Throws<ArgumentNullException>("symbols", () => new DelegateInvocationBodyRewriter(h, f, new Values(), f, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(f).Rewrite(null!));
    }

    // Only the call changes, to the method that throws.
    private static void AssertThrows(InvokedDelegatesFixture fixture, CliTypeIdentity? delegateType = null)
    {
        var body = Calling(fixture, fixture.Helper("RunInvoke", delegateType ?? fixture.Handler.Identity));

        var rewritten = Rewriter(fixture).Rewrite(body);

        var called = InvokedDelegatesFixture.Called(rewritten.Instructions[2]);
        Assert.Equal("RunUnsupported", called.Name);
        Assert.Equal([delegateType ?? fixture.Handler.Identity], called.Arguments.AsEnumerable());
        Assert.Equal(body.Instructions.RemoveAt(2), rewritten.Instructions.RemoveAt(2));
    }

    private static InvokedDelegatesFixture Fixture(CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        new(new MethodSignatureModel(result, [.. parameters]));

    private static DelegateInvocationBodyRewriter Rewriter(InvokedDelegatesFixture fixture) =>
        new(fixture.Helpers, fixture, new Values(), fixture, fixture.Helpers);

    private static CilMethodBody Calling(InvokedDelegatesFixture fixture, MethodInstanceModel? method = null) => Body(
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(1)),
        Instruction(2, CilOperation.Call, new CilOperand.MethodInstance(method ?? fixture.Helper("RunInvoke", fixture.Handler.Identity))),
        Instruction(3, CilOperation.Return));

    private sealed class Values : ISupportedParameterChecker
    {
        public bool Check(CliTypeIdentity type) => !type.Equals(Reference) && !type.Equals(Nothing);
    }
}

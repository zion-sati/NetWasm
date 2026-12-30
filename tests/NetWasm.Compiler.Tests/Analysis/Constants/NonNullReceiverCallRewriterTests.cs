// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class NonNullReceiverCallRewriterTests
{
    private static readonly NonNullBodyFlow BodyFlow = new(
        new ControlFlowGraphBuilderFactory().Create(),
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository()),
        Flow());

    private static CilMethodBody Rewrite(CilMethodBody body) => new NonNullReceiverCallRewriter(BodyFlow, new Calls()).Rewrite(body);

    private static (CilOperation, CilOperand?) CallVirtual(MethodInstanceModel method) =>
        (CilOperation.CallVirtual, new CilOperand.MethodInstance(method));

    private static CilOperation[] Calling(CilMethodBody body) =>
        [.. body.Instructions.Select(static instruction => instruction.Operation).Where(static operation => operation is CilOperation.Call or CilOperation.CallVirtual)];

    // The argument may be null at its first call, and is not where the test before the call says so.
    [Fact]
    public void ACallOnAReceiverThatIsNotNullChecksNothing()
    {
        var called = Method(2, returns: Void, isStatic: false);
        var body = Rewrite(Body(Method(1, returns: Void, parameters: [Object]),
            [New(Owner), CallVirtual(called), Arg(0), CallVirtual(called), Arg(0), StoreLocal(0), LoadLocal(0), Branch(CilOperation.BranchIfFalse, 10),
                LoadLocal(0), CallVirtual(called), Ret()], locals: [Object]).Body);

        Assert.Equal([CilOperation.Call, CilOperation.CallVirtual, CilOperation.Call], Calling(body));
        Assert.Equal(new CilOperand.MethodInstance(called), body.Instructions[1].Operand);
    }

    // No class overrides a final method, as those that implement an interface are unless they are declared virtual.
    [Fact]
    public void ACallOfAFinalMethodRunsNoOther()
    {
        var called = Method(2, returns: Void, isStatic: false, isVirtual: true);
        called = called with { Definition = called.Definition with { IsFinal = true } };

        Assert.Equal([CilOperation.Call], Calling(Rewrite(Body(Method(1, returns: Void), [New(Owner), CallVirtual(called), Ret()]).Body)));
    }

    // The receiver is the value below the call's arguments, which say nothing of it.
    [Fact]
    public void TheReceiverIsBelowTheArguments()
    {
        var called = Method(2, returns: Void, parameters: [Object], isStatic: false);
        var body = Rewrite(Body(Method(1, returns: Void, parameters: [Object]),
            [New(Owner), Arg(0), CallVirtual(called), Arg(0), New(Owner), CallVirtual(called), Ret()]).Body);

        Assert.Equal([CilOperation.Call, CilOperation.CallVirtual], Calling(body));
    }

    // A virtual method is found through the receiver, one without a body keeps the call its emitter knows, and a call
    // that resolves to nothing is not known to be either.
    [Theory]
    [InlineData("virtual")]
    [InlineData("no body")]
    [InlineData("unresolved")]
    [InlineData("no method")]
    [InlineData("may be null")]
    public void AnyOtherCallStays(string why)
    {
        var called = why switch
        {
            "virtual" => Method(2, returns: Void, isStatic: false, isVirtual: true),
            "no body" => Method(2, returns: Void, isStatic: false, rva: 0),
            "unresolved" => Method(2, returns: Void, isStatic: false, name: "Unresolved"),
            _ => Method(2, returns: Void, isStatic: false),
        };
        var body = Body(Method(1, returns: Void, parameters: [Object]),
            [why == "may be null" ? Arg(0) : New(Owner), CallVirtual(called), Ret()]).Body;
        if (why == "no method") body = body with { MethodInstance = null };

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new NonNullReceiverCallRewriter(null!, new Calls()));
        Assert.Throws<ArgumentNullException>(() => new NonNullReceiverCallRewriter(BodyFlow, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}

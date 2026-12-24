// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostCallbackWriterTests
{
    private static readonly HostInteropStatusAbi Status = new(0, 1, 0);

    [Fact]
    public void ADelegatesFunctionEntersThroughItsHandle()
    {
        var writer = new HostCallbackWriter([new("app", "f", 1, "call", ["i32"], "bool")],
            new SyncHostExportWriter(new HostExportFrameWriter(new ScalarHostParameterWriter(new FixedLowerer("i32")), HostCallEntry.Callback),
                new ScalarHostValueLifter()));
        ExpressionAssert.Equal(
            "callback => function (a0) { enterCallback(host, callback, \"call\", arguments.length, 1); let w0 = 0; "
            + "try { w0 = low(a0); return host.exports[\"call\"](callback.handle, w0) !== 0; } "
            + "catch (error) { throw exportFailure(host, \"call\", error); } finally { host.turnLater(); } }",
            ["host-callbacks.mjs#enterCallback", "host-export-call.mjs#exportFailure", "m#low"], writer.Write(Import("void"), 1));
    }

    [Fact]
    public void ADelegateArgumentIsItsFunction()
    {
        var argument = new CallbackHostArgumentLifter().Lift("callback", "a1")!;
        Assert.Equal(["a1"], argument.Names);
        ExpressionAssert.Equal("a1", [], argument.Value);
        Assert.Null(new CallbackHostArgumentLifter().Lift("i32", "a1"));
    }

    [Fact]
    public void ADelegateWithoutAFunctionIsAnError()
    {
        Assert.Throws<InvalidOperationException>(() => new HostCallbackWriter([], new NoFunctions()).Write(Import("void"), 1));
        Assert.Throws<InvalidOperationException>(() =>
            new HostCallbackWriter([new("app", "f", 1, "call", [], "void")], new NoFunctions()).Write(Import("void"), 1));
    }

    [Fact]
    public void JavaScriptOwnsTheDelegatesOfAnImport()
    {
        ExpressionAssert.Equal("givingCallbacks(host, 0, [[2, make1], [3, make2]], line(f))",
            ["host-callbacks.mjs#givingCallbacks", "m#make", "m#make", "m#line"], Given().Write(Import("void"), "f"));
        ExpressionAssert.Equal("line(f)", ["m#line"], Given().Write(new("app", "f", ["i32"], "void"), "f"));
        Assert.Null(Given().Write(Import("none"), "f"));
    }

    [Fact]
    public void ASubscriptionOwnsItsDelegates()
    {
        ExpressionAssert.Equal(
            "(a0, a0v, a1, a2, result) => { try { subscribe(host, <result>, [[a1, make1], [a2, make2]], ([a1, a2]) => f(a0 === 0 ? null : safeNumber(a0v), a1, a2)); return 0; } "
            + "catch (error) { host.errors.captureThrow(error); return 1; } }",
            ["host-callbacks.mjs#subscribe", "m#make", "m#make", "interop-safe-number.mjs#safeNumber"], Subscription().Write(Import("subscription"), "f"));
        Assert.Contains("subscribe(host, <result>, [], ([]) => f())",
            Subscription().Write(new("app", "f", [], "subscription"), "f")!.Code, StringComparison.Ordinal);
        Assert.Null(Subscription().Write(Import("promise"), "f"));
    }

    [Fact]
    public void APromiseCallsItsDelegates()
    {
        ExpressionAssert.Equal(
            "(a0, a0v, a1, a2, result) => { try { subscribePromise(host, <result>, [[a1, make1], [a2, make2]], () => f(a0 === 0 ? null : safeNumber(a0v))); return 0; } "
            + "catch (error) { host.errors.captureThrow(error); return 1; } }",
            ["host-callbacks.mjs#subscribePromise", "m#make", "m#make", "interop-safe-number.mjs#safeNumber"], Promise().Write(Import("promise"), "f"));
        Assert.Null(Promise().Write(Import("subscription"), "f"));
        Assert.Throws<InvalidOperationException>(() => Promise().Write(new("app", "f", ["callback", "i32", "callback"], "promise"), "f"));
        Assert.Throws<InvalidOperationException>(() => Promise().Write(new("app", "f", ["callback"], "promise"), "f"));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var arguments = Arguments();
        var makers = new FixedCallbacks();
        var lines = new HostStatusLineWriter(Status);
        Assert.Throws<ArgumentNullException>(() => new HostCallbackWriter(null!, new NoFunctions()));
        Assert.Throws<ArgumentNullException>(() => new HostCallbackWriter([], null!));
        Assert.Throws<ArgumentNullException>(() => new HostCallbackWriter([], new NoFunctions()).Write(null!, 0));
        Assert.Throws<ArgumentNullException>(() => new GivenCallbackHostImportWriter(null!, arguments, makers, Status));
        Assert.Throws<ArgumentNullException>(() => new GivenCallbackHostImportWriter(new Line(), null!, makers, Status));
        Assert.Throws<ArgumentNullException>(() => new GivenCallbackHostImportWriter(new Line(), arguments, null!, Status));
        Assert.Throws<ArgumentNullException>(() => new GivenCallbackHostImportWriter(new Line(), arguments, makers, null!));
        Assert.Throws<ArgumentNullException>(() => Given().Write(null!, "f"));
        Assert.Throws<ArgumentNullException>(() => new SubscriptionHostImportWriter(null!, makers, new MarkedAddress(), lines));
        Assert.Throws<ArgumentNullException>(() => new SubscriptionHostImportWriter(arguments, null!, new MarkedAddress(), lines));
        Assert.Throws<ArgumentNullException>(() => new SubscriptionHostImportWriter(arguments, makers, null!, lines));
        Assert.Throws<ArgumentNullException>(() => new SubscriptionHostImportWriter(arguments, makers, new MarkedAddress(), null!));
        Assert.Throws<ArgumentNullException>(() => Subscription().Write(null!, "f"));
        Assert.Throws<ArgumentNullException>(() => new PromiseHostImportWriter(null!, makers, new MarkedAddress(), lines));
        Assert.Throws<ArgumentNullException>(() => new PromiseHostImportWriter(arguments, null!, new MarkedAddress(), lines));
        Assert.Throws<ArgumentNullException>(() => new PromiseHostImportWriter(arguments, makers, null!, lines));
        Assert.Throws<ArgumentNullException>(() => new PromiseHostImportWriter(arguments, makers, new MarkedAddress(), null!));
        Assert.Throws<ArgumentNullException>(() => Promise().Write(null!, "f"));
    }

    // Its first parameter takes two Wasm values.
    private static HostInteropImport Import(string result) => new("app", "f", ["i52?", "callback", "callback"], result);

    private static HostArgumentWriter Arguments() => new(new CompositeHostArgumentLifter(
        [new NullableHostArgumentLifter(new ScalarHostValueLifter()), new CallbackHostArgumentLifter()]));

    private static GivenCallbackHostImportWriter Given() => new(new Line(), Arguments(), new FixedCallbacks(), Status);

    private static SubscriptionHostImportWriter Subscription() =>
        new(Arguments(), new FixedCallbacks(), new MarkedAddress(), new HostStatusLineWriter(Status));

    private static PromiseHostImportWriter Promise() =>
        new(Arguments(), new FixedCallbacks(), new MarkedAddress(), new HostStatusLineWriter(Status));

    private sealed class FixedCallbacks : IHostCallbackWriter
    {
        public HostExpression Write(HostInteropImport import, int parameter) => new($"make{parameter}", [new("m", "make")]);
    }

    private sealed class Line : IHostImportWriter
    {
        public HostExpression? Write(HostInteropImport import, string callee) =>
            import.Result == "none" ? null : new($"line({callee})", [new("m", "line")]);
    }

    private sealed class NoFunctions : IHostExportWriter
    {
        public HostExpression? Write(HostInteropExport exported) => null;
    }
}

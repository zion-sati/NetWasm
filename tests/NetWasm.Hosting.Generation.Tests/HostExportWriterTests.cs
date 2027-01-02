// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostExportWriterTests
{
    private const string Lowering = "host-argument-lowering.mjs";
    private const string Checking = "host-value-checking.mjs";
    private static readonly HostInteropTargetLayout Layout = new(4, 4, 8, 4, 8, 0, 4);

    [Fact]
    public void PassesAScalarAsItsValue()
    {
        var writer = new ScalarHostParameterWriter(new FixedLowerer("i32"));
        var parameter = writer.Write("i32", "a0", "w0")!;
        Assert.Equal(["w0"], parameter.Variables);
        Assert.Equal(("w0 = low(a0);", null, null), (parameter.Lower, parameter.Release, parameter.Abandon));
        Assert.Equal([new("m", "low")], parameter.Helpers);
        Assert.Null(writer.Write("string", "a0", "w0"));
    }

    [Theory]
    [InlineData("string", "checkString")]
    [InlineData("any", "checkAny")]
    [InlineData("error", "checkAny")]
    [InlineData("any[]", "checkArray")]
    [InlineData("string[]", "checkStrings")]
    [InlineData("object[]", "checkObjects")]
    public void PassesACheckedValueAsAHandleThatEndsWithTheCall(string type, string check) =>
        AssertParameter(new HandleHostParameterWriter(HostHandleTypes.Passing), type, ["w0"], $"w0 = lowerHandle(host, {check}(a0));",
            "releaseHandle(host, w0);", null, $"{Lowering}#lowerHandle", $"{Checking}#{check}", $"{Lowering}#releaseHandle");

    [Fact]
    public void PassesAnObjectAsAHandleItsWrapperOwns() =>
        AssertParameter(new ObjectHostParameterWriter(), "object", ["w0"], "w0 = lowerHandle(host, checkObject(a0));",
            null, "releaseHandle(host, w0);", $"{Lowering}#lowerHandle", $"{Checking}#checkObject", $"{Lowering}#releaseHandle");

    [Theory]
    [InlineData("bytes", 4, "stageArray32", "toNumbers", "Uint8Array")]
    [InlineData("u64[]", 8, "stageArray64", "toBigIntegers", "BigUint64Array")]
    public void PassesANumberArrayAsABlockTheProgramFrees(string type, int size, string stage, string convert, string constructor) =>
        AssertParameter(new NumberArrayHostParameterWriter(HostNumberArrays.All, Layout with { ManagedReferenceSize = size }), type,
            ["w0", "w0n"], $"[w0, w0n] = {stage}(host, {convert}(a0, {constructor}));", null, "freeBlock(host, w0);",
            $"host-array-staging.mjs#{stage}", $"host-number-arrays.mjs#{convert}", $"{Lowering}#freeBlock");

    [Fact]
    public void PassesANullableAsItsFlagAndValue()
    {
        var writer = new NullableHostParameterWriter(new FixedLowerer("i32"));
        AssertParameter(writer, "i32?", ["w0", "w0v"], "w0 = a0 == null ? 0 : 1; w0v = low(a0);", null, null, "m#low");
        Assert.Null(writer.Write("f64?", "a0", "w0"));
    }

    private static void AssertParameter(IHostParameterWriter writer, string type, string[] variables, string lower, string? release,
        string? abandon, params string[] helpers)
    {
        var parameter = writer.Write(type, "a0", "w0")!;
        Assert.Equal(variables, parameter.Variables);
        Assert.Equal((lower, release, abandon), (parameter.Lower, parameter.Release, parameter.Abandon));
        Assert.Equal(helpers, parameter.Helpers.Select(helper => $"{helper.Module}#{helper.Name}"));
        Assert.Null(writer.Write("i32", "a0", "w0"));
    }

    [Fact]
    public void ACompositeUsesTheFirstWriterThatTakesTheType()
    {
        var writer = new CompositeHostParameterWriter([new ScalarHostParameterWriter(new FixedLowerer("i32")), new HandleHostParameterWriter(HostHandleTypes.Passing)]);
        Assert.Equal("w = low(a);", writer.Write("i32", "a", "w")?.Lower);
        Assert.Equal("w = lowerHandle(host, checkString(a));", writer.Write("string", "a", "w")?.Lower);
        Assert.Null(writer.Write("callback", "a", "w"));
    }

    [Fact]
    public void AnExportWithoutArgumentsOrResultOnlyCalls() =>
        ExpressionAssert.Equal(
            "function () { const leave = enterExport(host, \"run\", arguments.length, 0); try { host.exports[\"run\"](); } "
            + "catch (error) { throw exportFailure(host, \"run\", error); } finally { leave(); host.turn(); } }",
            ["host-export-call.mjs#enterExport", "host-export-call.mjs#exportFailure"],
            Writer().Write(new HostInteropExport("run", [], "void")));

    [Fact]
    public void AnExportLowersCallsLiftsAndReleases() =>
        ExpressionAssert.Equal(
            "function (a0, a1, a2) { const leave = enterExport(host, \"join\", arguments.length, 3); let w0 = 0, w1 = 0, w2 = 0; "
            + "let entered = false; try { w0 = low(a0); w1 = lowerHandle(host, checkString(a1)); w2 = lowerHandle(host, checkObject(a2)); entered = true; "
            + "return host.exports[\"join\"](w0, w1, w2) !== 0; } catch (error) { throw exportFailure(host, \"join\", error); } "
            + "finally { releaseHandle(host, w1); if (!entered) { releaseHandle(host, w2); } leave(); host.turn(); } }",
            ["host-export-call.mjs#enterExport", "host-export-call.mjs#exportFailure", "m#low", $"{Lowering}#lowerHandle",
                $"{Checking}#checkString", $"{Lowering}#releaseHandle", $"{Lowering}#lowerHandle", $"{Checking}#checkObject", $"{Lowering}#releaseHandle"],
            Writer().Write(new HostInteropExport("join", ["i32", "string", "object"], "bool")));

    [Fact]
    public void AnAsyncExportGivesAPromiseAndTakesASignal() =>
        ExpressionAssert.Equal(
            "(...given) => { const signal = takeSignal(given, 1); const [a0] = given; "
            + "const leave = enterExport(host, \"load\", given.length, 1); let w0 = 0; "
            + "try { if (signal?.aborted) return Promise.reject(signal.reason); w0 = low(a0); "
            + "return observeTask(host, \"load\", { status: \"s\", result: \"r\", watch: \"w\", complete: \"c\" }, host.exports[\"load\"](w0), signal, value => value !== 0); } "
            + "catch (error) { return Promise.reject(exportFailure(host, \"load\", error)); } finally { leave(); host.turn(); } }",
            ["host-export-call.mjs#enterExport", "host-export-call.mjs#exportFailure", "m#low",
                "host-async-export.mjs#observeTask", "host-call-signal.mjs#takeSignal"],
            Async().Write(AsyncExport));

    [Fact]
    public void AnAsyncExportWithoutResultReadsNone()
    {
        var code = Async().Write(AsyncExport with { Parameters = [], Result = "void", ResultExport = null })!.Code;
        Assert.StartsWith("(...given) => { const signal = takeSignal(given, 0); const leave", code, StringComparison.Ordinal);
        Assert.Contains("{ status: \"s\", watch: \"w\", complete: \"c\" }, host.exports[\"load\"](), signal, null);", code, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAsyncExportNeedsItsHelpersAndAKnownResult()
    {
        Assert.Null(Async().Write(new HostInteropExport("run", [], "void")));
        Assert.Throws<InvalidOperationException>(() => Async().Write(AsyncExport with { StatusExport = null }));
        Assert.Throws<InvalidOperationException>(() => Async().Write(AsyncExport with { WatchExport = null }));
        Assert.Throws<InvalidOperationException>(() => Async().Write(AsyncExport with { Result = "callback" }));
    }

    [Fact]
    public void LeavesAsyncExportsAndRefusesUnknownTypes()
    {
        Assert.Null(Writer().Write(new HostInteropExport("run", [], "void") { AsyncReturn = "task" }));
        Assert.Throws<InvalidOperationException>(() => Writer().Write(new HostInteropExport("run", ["callback"], "void")));
        Assert.Throws<InvalidOperationException>(() => Writer().Write(new HostInteropExport("run", [], "callback")));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ScalarHostParameterWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new HandleHostParameterWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostParameterWriter(null!, Layout));
        Assert.Throws<ArgumentNullException>(() => new NumberArrayHostParameterWriter(HostNumberArrays.All, null!));
        Assert.Throws<ArgumentNullException>(() => new NullableHostParameterWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostParameterWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new HostExportFrameWriter(null!, HostCallEntry.Export));
        Assert.Throws<ArgumentNullException>(() => new HostExportFrameWriter(new ObjectHostParameterWriter(), null!));
        Assert.Throws<ArgumentNullException>(() => new SyncHostExportWriter(null!, new ScalarHostValueLifter()));
        Assert.Throws<ArgumentNullException>(() => new SyncHostExportWriter(Frame(), null!));
        Assert.Throws<ArgumentNullException>(() => new AsyncHostExportWriter(null!, new ScalarHostValueLifter()));
        Assert.Throws<ArgumentNullException>(() => new AsyncHostExportWriter(Frame(), null!));
        Assert.Throws<ArgumentNullException>(() => Async().Write(null!));
        Assert.Throws<ArgumentNullException>(() => Frame().Write(null!, new("", "", "", "", call => new(call), failure => failure)));
        Assert.Throws<ArgumentNullException>(() => Frame().Write(AsyncExport, null!));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!));
    }

    private static HostInteropExport AsyncExport => new("load", ["i32"], "bool")
    {
        AsyncReturn = "task",
        StatusExport = "s",
        ResultExport = "r",
        WatchExport = "w",
        CompleteExport = "c",
    };

    private static HostExportFrameWriter Frame() => new(new CompositeHostParameterWriter(
        [new ScalarHostParameterWriter(new FixedLowerer("i32")), new HandleHostParameterWriter(HostHandleTypes.Passing), new ObjectHostParameterWriter()]), HostCallEntry.Export);

    private static SyncHostExportWriter Writer() => new(Frame(), new ScalarHostValueLifter());

    private static AsyncHostExportWriter Async() => new(Frame(), new ScalarHostValueLifter());
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class JavaScriptExportDeclarerTests
{
    private static readonly WorkerJavaScriptExport Add = new("add", ["i32", "string"], "i64", null);
    private static readonly WorkerJavaScriptExport Load = new("load", ["bytes"], "void", "task");

    [Fact]
    public void APageReturnsSynchronousResultsDirectly()
    {
        var declarer = new PageJavaScriptExportDeclarer(new FixedNames("left", "right"));

        Assert.Equal("\"add\"(left: number, right: string | null): bigint;", declarer.Declare(Add));
        Assert.Equal("\"load\"(left: Uint8Array | null, options?: NetWasmCallOptions): Promise<void>;",
            declarer.Declare(Load));
    }

    [Fact]
    public void AWorkerReturnsAPromiseForEveryExport()
    {
        var declarer = new WorkerJavaScriptExportDeclarer(new FixedNames("left", "right"));

        Assert.Equal(
            "\"add\"(left: number, right: string | null, options?: NetWasmWorkerCallOptions): Promise<bigint>;",
            declarer.Declare(Add));
    }

    [Fact]
    public void NamesAvoidWhatTheGeneratedMemberUses()
    {
        var export = new WorkerJavaScriptExport("run", ["i32", "i32"], "void", null) { ParameterNames = ["options", "session"] };

        Assert.Equal(["options", "session"], new PageJavaScriptExportParameterNamer().Name(export));
        var asynchronous = new PageJavaScriptExportParameterNamer().Name(export with { AsyncReturn = "task" });
        Assert.NotEqual("options", asynchronous[0]);
        Assert.Equal("session", asynchronous[1]);
        Assert.DoesNotContain(new WorkerJavaScriptExportParameterNamer().Name(export), name => name is "options" or "session");
    }

    // Only a result can be void; a scalar is null only where C# says so.
    [Fact]
    public void ScalarsMapToTheirTypeScriptTypes()
    {
        Assert.Equal("boolean", JavaScriptExportTypes.TypeScriptType("bool", allowVoid: false));
        Assert.Equal("boolean | null", JavaScriptExportTypes.TypeScriptType("bool?", allowVoid: false));
        Assert.Equal("void", JavaScriptExportTypes.TypeScriptType("void", allowVoid: true));
        Assert.Throws<InvalidTaskInputException>(() => JavaScriptExportTypes.TypeScriptType("void", allowVoid: false));
        foreach (var number in (string[])["i8", "u8", "i16", "u16", "i32", "u32", "f32", "f64", "i52"])
            Assert.Equal("number", JavaScriptExportTypes.TypeScriptType(number, allowVoid: false));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PageJavaScriptExportDeclarer(null!));
        Assert.Throws<ArgumentNullException>(() => new WorkerJavaScriptExportDeclarer(null!));
    }

    private sealed class FixedNames(params string[] names) : IJavaScriptExportParameterNamer
    {
        public System.Collections.Immutable.ImmutableArray<string> Name(WorkerJavaScriptExport export) => [.. names];
    }
}

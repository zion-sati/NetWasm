// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Hosting.Generation;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class UnsupportedInteropTypeFinderTests
{
    private readonly UnsupportedInteropTypeFinder _finder = new();

    [Theory]
    [InlineData("bool")]
    [InlineData("i64")]
    [InlineData("i52")]
    [InlineData("f32")]
    [InlineData("string")]
    [InlineData("object")]
    [InlineData("bytes")]
    [InlineData("date")]
    [InlineData("i32?")]
    [InlineData("f64[]")]
    [InlineData("i16-view")]
    [InlineData("any")]
    [InlineData("string[]")]
    [InlineData("memory-view")]
    public void ServesCommonTypes(string type) =>
        Assert.Null(_finder.Find(Request([new("app", "f", [type], type)], [new("g", [type], type)])));

    [Fact]
    public void ServesAProgramWithNoInterop() => Assert.Null(_finder.Find(Request([], [])));

    [Theory]
    [InlineData("i32", "callback", "callback")]
    [InlineData("callback?", "void", "callback?")]
    [InlineData("odd?", "date", "odd?")]
    public void NamesAnImportAndItsType(string parameter, string result, string named) =>
        Assert.Equal($"[JSImport] app.f uses the type {named}",
            _finder.Find(Request([new("app", "f", ["i32", parameter], result)], [])));

    [Theory]
    [InlineData("callback", "void", "callback")]
    [InlineData("subscription", "void", "subscription")]
    [InlineData("i32", "promise", "promise")]
    [InlineData("string", "odd", "odd")]
    public void NamesAnExportAndItsType(string parameter, string result, string named) =>
        Assert.Equal($"[JSExport] g uses the type {named}",
            _finder.Find(Request([new("app", "f", [], "void")], [new("g", [parameter], result)])));

    [Theory]
    [InlineData("void")]
    [InlineData("subscription")]
    [InlineData("promise")]
    public void ServesAnImportsDelegates(string result) =>
        Assert.Null(_finder.Find(Request([new("app", "f", ["callback", "subscription", "callback"], result)], [])));

    [Theory]
    [InlineData("i32", "string", null)]
    [InlineData("odd", "void", "odd")]
    [InlineData("i32", "callback", "callback")]
    public void NamesADelegatesType(string parameter, string result, string? named)
    {
        var request = Request([new("app", "f", ["callback"], "void")], []);
        Assert.Equal(named is null ? null : $"a delegate of [JSImport] app.f uses the type {named}", _finder.Find(request with
        {
            Interop = request.Interop with { Callbacks = [new("app", "f", 0, "call", ["i32", parameter], result)] },
        }));
    }

    [Fact]
    public void RequiresARequest() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));

    private static JavaScriptHostRequest Request(
        ImmutableArray<HostInteropImport> imports, ImmutableArray<HostInteropExport> exports) =>
        new(new HostInteropManifest(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), imports, exports), [new("$root", "[waitable-set-new]")], "");
}

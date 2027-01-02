// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ServedHttpTests
{
    private const string Client = ServedHttpWasiFunctionWriter.Client;
    private const string Types = ServedHttpWasiFunctionWriter.Types;

    private static readonly WasmFunctionImport Send = new(Client + "@0.3.2", "[async-lower]send");
    private static readonly WasmFunctionImport Drop = new($"cm32p2|{Types}@0.3", "fields_drop");

    [Fact]
    public void TheAppsClientGetsTheHostsClasses()
    {
        var function = Writer().Write(Request(new ServedWasiInterface(Client, "./client.mjs")), Send)!;
        Assert.Equal(
            "serveSend(http, host, { Fields: HttpFields, Request: HttpRequest, Response: HttpResponse }, wasi_http_client_send)",
            function.Code.Code);
        Assert.Equal(
            [
                new("host-served-http.mjs", "serveSend"),
                new("http-messages.mjs", "Fields") { Alias = "HttpFields" },
                new("http-messages.mjs", "Request") { Alias = "HttpRequest" },
                new("http-messages.mjs", "Response") { Alias = "HttpResponse" },
                new("./client.mjs", "send") { Alias = "wasi_http_client_send" },
            ],
            function.Code.Helpers);
        Assert.Same(HostWasiStates.Http, function.State);
    }

    [Fact]
    public void AnAppMayHaveTheClassesToo()
    {
        var function = Writer().Write(Request(new(Client, null), new(Types + "@0.3", null)), Send)!;
        Assert.Equal(
            "serveSend(http, host, { "
            + "Fields: suppliedClass(wasi.modules, \"wasi:http/types@0.3\", \"Fields\"), "
            + "Request: suppliedClass(wasi.modules, \"wasi:http/types@0.3\", \"Request\"), "
            + "Response: suppliedClass(wasi.modules, \"wasi:http/types@0.3\", \"Response\") }, "
            + "suppliedFunction(wasi.modules, \"wasi:http/client\", \"send\"))",
            function.Code.Code);
        Assert.DoesNotContain(function.Code.Helpers, helper => helper.Module == "http-messages.mjs");
    }

    [Theory]
    [InlineData("[async-lower][future-read-1][static]request.new", "readServedTrailers(http)")]
    [InlineData("[async-lower][future-read-2][static]request.new", "readServedOutcome(http)")]
    [InlineData("[static]request.new", "requests")]
    public void OnlyWhatTheAppAnswersIsReadAnotherWay(string name, string code) =>
        Assert.Equal(code, Writer().Write(Request(new ServedWasiInterface(Client, null)), new(Types + "@0.3.2", name))?.Code.Code);

    [Fact]
    public void OtherImportsAreOthers()
    {
        Assert.Equal("others", Writer().Write(Request(), Send)?.Code.Code);
        Assert.Equal("others", Writer().Write(Request(new ServedWasiInterface(Types, null)), Drop)?.Code.Code);
        Assert.Equal("others", Writer().Write(Request(new ServedWasiInterface(Client, null)), new("wasi:clocks/system-clock@0.3", "now"))?.Code.Code);
    }

    [Fact]
    public void ClassesNobodyUsesAreRefused()
    {
        var finder = new IncompleteServedGroupFinder(Types, Client);
        Assert.Equal(
            "an app that serves wasi:http/types has to serve wasi:http/client too, which uses its objects",
            finder.Find(Request(new ServedWasiInterface(Types, null))));
        Assert.Null(finder.Find(Request(new(Types, null), new(Client, null))));
        Assert.Null(finder.Find(Request(new ServedWasiInterface(Client, null))));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        var (functions, classes, others) = (Callees(ServedFunctionCalleeWriter.SuppliedFunction), Callees(ServedFunctionCalleeWriter.SuppliedClass), new Named("others"));
        Assert.Throws<ArgumentNullException>("functions", () => new ServedHttpWasiFunctionWriter(null!, classes, others, others));
        Assert.Throws<ArgumentNullException>("classes", () => new ServedHttpWasiFunctionWriter(functions, null!, others, others));
        Assert.Throws<ArgumentNullException>("requests", () => new ServedHttpWasiFunctionWriter(functions, classes, null!, others));
        Assert.Throws<ArgumentNullException>("others", () => new ServedHttpWasiFunctionWriter(functions, classes, others, null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!, Send));
        Assert.Throws<ArgumentNullException>("import", () => Writer().Write(Request(), null!));
        Assert.Throws<ArgumentNullException>("supplied", () => Callees(null!));
        Assert.Throws<ArgumentException>("interfaceName", () => new IncompleteServedGroupFinder("", Client));
        Assert.Throws<ArgumentException>("user", () => new IncompleteServedGroupFinder(Types, ""));
        Assert.Throws<ArgumentNullException>("request", () => new IncompleteServedGroupFinder(Types, Client).Find(null!));
    }

    private static ServedHttpWasiFunctionWriter Writer() => new(
        Callees(ServedFunctionCalleeWriter.SuppliedFunction), Callees(ServedFunctionCalleeWriter.SuppliedClass),
        new Named("requests"), new Named("others"));

    private static ServedFunctionCalleeWriter Callees(HostHelper supplied) => new(supplied);

    private static JavaScriptHostRequest Request(params ServedWasiInterface[] served) =>
        new(new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [], "") { ServedInterfaces = [.. served] };

    private sealed class Named(string name) : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => new(new(name), null);
    }
}

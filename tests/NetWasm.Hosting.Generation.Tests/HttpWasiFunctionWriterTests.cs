// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HttpWasiFunctionWriterTests
{
    private const string Types = "cm32p2|wasi:http/types@0.3";
    private const string Lowered = "wasi:http/types@0.3.2";
    private const string Client = "wasi:http/client@0.3.2";
    private const string Send = "[async-lower]send";

    [Theory]
    [InlineData(Client, Send, "send(http)")]
    [InlineData(Types, "fields_drop", "dropResource(http)")]
    [InlineData(Types, "request-options_drop", "dropResource(http)")]
    [InlineData("cm64p2|wasi:http/types@0.3", "[static]request.new", "createRequest(http)")]
    [InlineData(Types, "[method]response.get-status-code", "getStatusCode(http)")]
    [InlineData(Lowered, "[async-lower][stream-read-0][static]request.new", "http.streams.read")]
    [InlineData(Types, "[stream-cancel-read-0][static]request.new", "http.streams.cancelRead")]
    [InlineData(Types, "[stream-cancel-write-0][static]request.new", "http.streams.cancelWrite")]
    [InlineData(Types, "[stream-drop-writable-0][static]request.new", "http.streams.endWrite")]
    [InlineData(Types, "[future-new-2][static]request.new", "http.futures.open")]
    [InlineData(Lowered, "[async-lower][future-read-1][static]request.new", "readTrailersFuture(http)")]
    [InlineData(Lowered, "[async-lower][future-read-2][static]request.new", "readOutcomeFuture(http)")]
    public void ServesAProgramThatSendsRequests(string module, string name, string code)
    {
        var function = Writer().Write(Request(), new(module, name));
        Assert.Equal(code, function?.Code.Code);
        Assert.Equal("http", function?.State?.Variable);
    }

    [Fact]
    public void ItsStateIsMadeFromTheProgramsWaits()
    {
        var table = new HostWasiTableWriter(new WaitingWasiFunctionWriter(Writer()))
            .Write(Request(new(Client, Send), new("$root", "[subtask-drop]")));
        Assert.Equal("""
            (host, wasi) {
                const canonical = createCanonicalMemory32(host);
                const waits = createWaits(host, canonical);
                const http = createHttp(host, canonical, waits);
                return {
                ["$root"]: {
                  ["[subtask-drop]"]: waits.subtasks.drop,
                },
                ["wasi:http/client@0.3.2"]: {
                  ["[async-lower]send"]: send(http),
                },
                };
              }
            """.ReplaceLineEndings("\n"), table.Code);
        Assert.Equal(["createCanonicalMemory32", "createHttp", "createWaits", "send"],
            table.Helpers.Select(helper => helper.Name).Distinct().Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("app", "fields_drop")]
    [InlineData(Types, "[method]request.set-options")]
    [InlineData("wasi:clocks/system-clock@0.3.2", "now")]
    public void EveryOtherImportIsTheNextWriters(string module, string name)
    {
        var own = new HostWasiFunction(new("own"), null);
        Assert.Same(own, Writer(own).Write(Request(), new(module, name)));
        Assert.Null(Writer().Write(Request(), new(module, name)));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>("others", () => new HttpWasiFunctionWriter(null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!, new(Client, Send)));
        Assert.Throws<ArgumentNullException>("import", () => Writer().Write(Request(), null!));
    }

    private static HttpWasiFunctionWriter Writer(HostWasiFunction? others = null) => new(new Fixed(others));

    private static JavaScriptHostRequest Request(params WasmFunctionImport[] imports) => new(
        new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [.. imports], "");

    private sealed class Fixed(HostWasiFunction? function) : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => function;
    }
}

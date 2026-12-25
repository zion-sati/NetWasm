// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class NoSocketsWasiFunctionWriterTests
{
    private const string Types = "cm32p2|wasi:sockets/types@0.3";

    [Theory]
    [InlineData(Types, "[static]tcp-socket.create", "refuseSocket(canonical)", "refuseSocket")]
    [InlineData("cm64p2|wasi:sockets/types@0.3", "[static]udp-socket.create", "refuseSocket(canonical)", "refuseSocket")]
    [InlineData("wasi:sockets/ip-name-lookup@0.3.2", "[async-lower]resolve-addresses", "refuseLookup(canonical)", "refuseLookup")]
    [InlineData(Types, "tcp-socket_drop", "unexpectedSocket", "unexpectedSocket")]
    [InlineData("wasi:sockets/types@0.3.2", "[async-lower][method]tcp-socket.connect", "unexpectedSocket", "unexpectedSocket")]
    [InlineData("cm32p2|wasi:tls/client@0.3.0-draft", "[constructor]connector", "unexpectedSocket", "unexpectedSocket")]
    [InlineData("cm32p2|wasi:tls/types@0.3.0-draft", "error_drop", "unexpectedSocket", "unexpectedSocket")]
    public void AnswersTheSocketFunctions(string module, string name, string code, string helper)
    {
        var function = new NoSocketsWasiFunctionWriter(new Fixed(null)).Write(Request, new(module, name))!;
        Assert.Equal(code, function.Code.Code);
        Assert.Equal(new HostHelper("host-wasi-no-sockets.mjs", helper), Assert.Single(function.Code.Helpers));
        Assert.Null(function.State);
    }

    [Theory]
    [InlineData("wasi:http/client@0.3.2", "[async-lower]send")]
    [InlineData("wasi:sockets/types@0.2.8", "[static]tcp-socket.create")]
    [InlineData("$root", "[waitable-join]")]
    public void EveryOtherImportIsTheNextWriters(string module, string name)
    {
        var own = new HostWasiFunction(new("own"), null);
        Assert.Same(own, new NoSocketsWasiFunctionWriter(new Fixed(own)).Write(Request, new(module, name)));
        Assert.Null(new NoSocketsWasiFunctionWriter(new Fixed(null)).Write(Request, new(module, name)));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        var writer = new NoSocketsWasiFunctionWriter(new Fixed(null));
        Assert.Throws<ArgumentNullException>("others", () => new NoSocketsWasiFunctionWriter(null!));
        Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!, new(Types, "f")));
        Assert.Throws<ArgumentNullException>("import", () => writer.Write(Request, null!));
    }

    private static JavaScriptHostRequest Request { get; } = new(
        new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [], "");

    private sealed class Fixed(HostWasiFunction? function) : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => function;
    }
}

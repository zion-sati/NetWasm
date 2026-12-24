// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class AdapterWasiFunctionWriterTests
{
    private static readonly WasmFunctionImport Socket = new("wasi:sockets/types@0.3.2", "[method]tcp-socket.connect");

    [Fact]
    public void TheAdapterHasEveryImport()
    {
        var table = new HostWasiTableWriter(new AdapterWasiFunctionWriter(new Own(null))).Write(
            Request(Socket, new("$root", "[waitable-join]")) with { UsesAdapter = true });
        Assert.Equal("""
            (host, wasi) {
                const canonical = createCanonicalMemory32(host);
                const adapter = wasi.createImports(host);
                return {
                ["$root"]: {
                  ["[waitable-join]"]: adapter["$root"]["[waitable-join]"],
                },
                ["wasi:sockets/types@0.3.2"]: {
                  ["[method]tcp-socket.connect"]: adapter["wasi:sockets/types@0.3.2"]["[method]tcp-socket.connect"],
                },
                };
              }
            """.ReplaceLineEndings("\n"), table.Code);
    }

    [Fact]
    public void AProgramWithoutOneUsesTheNextWriter()
    {
        var own = new HostWasiFunction(new("own"), null);
        Assert.Same(own, new AdapterWasiFunctionWriter(new Own(own)).Write(Request(Socket), Socket));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        var writer = new AdapterWasiFunctionWriter(new Own(null));
        Assert.Throws<ArgumentNullException>("others", () => new AdapterWasiFunctionWriter(null!));
        Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!, Socket));
        Assert.Throws<ArgumentNullException>("import", () => writer.Write(Request(), null!));
    }

    private static JavaScriptHostRequest Request(params WasmFunctionImport[] imports) =>
        new(new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [.. imports], "");

    private sealed class Own(HostWasiFunction? function) : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => function;
    }
}

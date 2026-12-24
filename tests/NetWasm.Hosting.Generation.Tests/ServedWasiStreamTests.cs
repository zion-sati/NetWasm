// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ServedWasiStreamTests
{
    private static readonly HostWasiFunction Host = new(new("the host's"), null);

    [Theory]
    [InlineData("stdout", "[stream-new-0]write-via-stream", "stdout.open")]
    [InlineData("stdout", "[async-lower][stream-write-0]write-via-stream", "stdout.write")]
    [InlineData("stdout", "[stream-drop-writable-0]write-via-stream", "stdout.end")]
    [InlineData("stderr", "[async-lower][future-read-1]write-via-stream", "stderr.readResult")]
    [InlineData("stderr", "[future-drop-readable-1]write-via-stream", "stderr.drop")]
    [InlineData("stdin", "[async-lower][stream-read-0]read-via-stream", "serveFunction(host, \"wasi:cli/stdin readViaStream\", stdin.read)")]
    [InlineData("stdin", "[stream-drop-readable-0]read-via-stream", "serveFunction(host, \"wasi:cli/stdin readViaStream\", stdin.end)")]
    [InlineData("stdin", "[async-lower][future-read-1]read-via-stream", "serveFunction(host, \"wasi:cli/stdin readViaStream\", stdin.readResult)")]
    [InlineData("stdin", "[future-drop-readable-1]read-via-stream", "stdin.drop")]
    public void TheHostWorksOnTheStreamTheAppServes(string stream, string import, string code)
    {
        var written = Writer().Write(Request($"wasi:cli/{stream}@0.3"), Import(stream, import))!;
        Assert.Equal(code, written.Code.Code);
        Assert.Equal(stream, written.State!.Variable);
    }

    // C# waits for a read that has no bytes yet, if only to be told that it cannot.
    [Fact]
    public void InputIsReadWithTheWaits() => Assert.Same(HostWasiStates.Waits, ServedWasiStreams.Input.Needs);

    // What the app's function works on is what the other calls of its stream do.
    [Fact]
    public void TheAppsFunctionSharesTheStream()
    {
        foreach (var stream in new[] { "stdin", "stdout", "stderr" })
        {
            var function = Assert.Single(ServedWasiFunctions.All[$"wasi:cli/{stream}"]).Value;
            Assert.Equal(stream, function.Given);
            Assert.All(ServedWasiStreams.Calls.Where(call => call.Key.StartsWith($"wasi:cli/{stream}#", StringComparison.Ordinal)),
                call => Assert.Same(function.State, call.Value.State));
        }
    }

    [Fact]
    public void AnythingElseIsForTheOtherWriter()
    {
        const string Open = "[stream-new-0]write-via-stream";
        Assert.Same(Host, Writer().Write(Request("wasi:cli/stderr"), Import("stdout", Open)));
        Assert.Same(Host, Writer().Write(Request("wasi:cli/stdout"), Import("stdout", "write-via-stream")));
        Assert.Same(Host, Writer().Write(Request("wasi:cli/stdout"), new("app", Open)));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>("calls", () => new ServedWasiStreamWriter(null!, new Others()));
        Assert.Throws<ArgumentNullException>("others", () => new ServedWasiStreamWriter(ServedWasiStreams.Calls, null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!, Import("stdout", "f")));
        Assert.Throws<ArgumentNullException>("import", () => Writer().Write(Request(), null!));
    }

    private static ServedWasiStreamWriter Writer() => new(ServedWasiStreams.Calls, new Others());

    private static WasmFunctionImport Import(string stream, string name) => new($"cm32p2|wasi:cli/{stream}@0.3", name);

    private static JavaScriptHostRequest Request(params string[] served) =>
        new(new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [], "")
        {
            ServedInterfaces = [.. served.Select(name => new ServedWasiInterface(name, null))],
        };

    private sealed class Others : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => Host;
    }
}

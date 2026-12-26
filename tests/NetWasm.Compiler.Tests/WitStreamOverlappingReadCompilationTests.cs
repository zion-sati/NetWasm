// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A response body is a received stream<u8>, and the Component Model traps on a copy from an end that is already copying.
// Reads started during another must therefore wait for their turn, and each gets the next bytes, as on desktop .NET.
public sealed class WitStreamOverlappingReadCompilationTests
{
    private const string Source = """
        using System;
        using System.IO;
        using System.Net;
        using System.Net.Http;
        using System.Net.Sockets;
        using System.Text;
        using System.Threading;
        using System.Threading.Tasks;
        namespace OverlapFixture;
        internal static class Program
        {
            public static async Task<int> Main()
            {
                await With("in order", async (body, send) =>
                {
                    var order = "";
                    async Task<string> Tracked(string name) { var text = await Read(body, 4); order += name; return text; }
                    var reads = new[] { Tracked("1"), Tracked("2"), Tracked("3") };
                    // Enough for the first two at once, so the second does not wait for the host.
                    await send("efghijkl");
                    var both = await reads[0] + " " + await reads[1];
                    var waits = !reads[2].IsCompleted;
                    await send("mnop");
                    return both + ", third waits " + waits + ", " + await reads[2] + ", completed " + order;
                });
                await With("synchronous behind two", async (body, send) =>
                {
                    var first = Read(body, 4);
                    var second = Read(body, 4);
                    await send("efghijklmnop");
                    var third = ReadNow(body, 4);
                    return await first + " " + await second + " " + third;
                });
                await With("synchronous behind a loop", async (body, send) =>
                {
                    var loop = Rest(body);
                    await send("efghijklmnop");
                    var second = ReadNow(body, 4);
                    return second + ", loop " + await loop;
                });
                // Cancelling a read ends the exchange, so the other reads fail, as on desktop .NET.
                await With("queued read cancelled", async (body, send) =>
                {
                    using var source = new CancellationTokenSource();
                    var first = Read(body, 4);
                    var second = Read(body, 4, source.Token);
                    var third = Read(body, 4);
                    source.Cancel();
                    return await second + ", " + await first + ", " + await third;
                });
                await With("waiting read cancelled", async (body, send) =>
                {
                    using var source = new CancellationTokenSource();
                    var first = Read(body, 4, source.Token);
                    var second = Read(body, 4);
                    source.Cancel();
                    return await first + ", " + await second;
                });
                await With("disposed", async (body, send) =>
                {
                    var reads = new[] { Read(body, 4), Read(body, 4), Read(body, 4) };
                    body.Dispose();
                    return await reads[0] + ", " + await reads[1] + ", " + await reads[2];
                });
                await With("past the end", async (body, send) =>
                {
                    var reads = new[] { Read(body, 16), Read(body, 16), Read(body, 16) };
                    await send("efghijklmnop");
                    return await reads[0] + ", " + await reads[1] + ", " + await reads[2];
                });
                await With("empty buffer", async (body, send) =>
                {
                    var first = Read(body, 4);
                    var empty = await body.ReadAsync(Memory<byte>.Empty);
                    var waits = !first.IsCompleted;
                    await send("efgh");
                    return empty + ", first waits " + waits + ", " + await first;
                });
                await With("many", async (body, send) =>
                {
                    var reads = new Task<string>[12];
                    for (var i = 0; i < reads.Length; i++) { reads[i] = Read(body, 1); }
                    await send("efghijklmnop");
                    return string.Concat(await Task.WhenAll(reads));
                });
                return 0;
            }

            // A response whose body has given its first 4 bytes of 16, and nothing more until `send`.
            private static async Task With(string name, Func<Stream, Func<string, Task>, Task<string>> use)
            {
                using var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                using var client = new HttpClient();
                var request = client.GetAsync("http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/",
                    HttpCompletionOption.ResponseHeadersRead);
                using var connection = await Received(server);
                await Send(connection, "HTTP/1.1 200 OK\r\nContent-Length: 16\r\n\r\nabcd");
                using var response = await request;
                using var body = await response.Content.ReadAsStreamAsync();
                Console.Write(name + ": " + await Read(body, 4) + " | ");
                Console.WriteLine(await use(body, text => Send(connection, text)));
            }

            private static async Task<string> Rest(Stream body)
            {
                var all = "";
                for (var text = await Read(body, 4); text != "end"; text = await Read(body, 4)) { all += text; }
                return all;
            }

            // Matches by type: a built program does not keep exception type names.
            private static async Task<string> Read(Stream body, int count, CancellationToken token = default)
            {
                var buffer = new byte[count];
                try { return Text(buffer, await body.ReadAsync(buffer, token)); }
                catch (OperationCanceledException exception) { return "cancelled " + (exception.CancellationToken == token); }
                catch (ObjectDisposedException) { return "disposed"; }
            }

            private static string ReadNow(Stream body, int count)
            {
                var buffer = new byte[count];
                return Text(buffer, body.Read(buffer, 0, count));
            }

            private static string Text(byte[] buffer, int count) =>
                count == 0 ? "end" : Encoding.ASCII.GetString(buffer, 0, count);

            private static async Task Send(TcpClient connection, string text) =>
                await connection.GetStream().WriteAsync(Encoding.ASCII.GetBytes(text));

            private static async Task<TcpClient> Received(TcpListener server)
            {
                var connection = await server.AcceptTcpClientAsync();
                var last = 0;
                var one = new byte[1];
                while (last != 0x0d0a0d0a)
                {
                    await connection.GetStream().ReadExactlyAsync(one);
                    last = last << 8 | one[0];
                }
                return connection;
            }
        }
        """;

    private const string Expected = """
        in order: abcd | efgh ijkl, third waits True, mnop, completed 123
        synchronous behind two: abcd | efgh ijkl mnop
        synchronous behind a loop: abcd | ijkl, loop efghmnop
        queued read cancelled: abcd | cancelled True, disposed, disposed
        waiting read cancelled: abcd | cancelled True, disposed
        disposed: abcd | disposed, disposed, disposed
        past the end: abcd | efghijklmnop, end, end
        empty buffer: abcd | 0, first waits True, efgh
        many: abcd | efghijklmnop

        """;

    [Fact]
    public async Task EachReadWaitsForTheOneBeforeIt()
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, Source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Asynchronous);

        var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
            assets.Root, "-S", "inherit-network,http", component);

        Assert.True(exitCode == 0, $"exit code {exitCode}: {output}{error}");
        Assert.Equal(Expected, output);
    }
}

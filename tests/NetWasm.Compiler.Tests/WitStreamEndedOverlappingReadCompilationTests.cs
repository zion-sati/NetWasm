// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A synchronous read that waits for the read before it ends that one as awaiting it does: when its token is cancelled, or
// the response disposed. Once a program has made a synchronous call, a token's timer runs its callbacks meanwhile, which
// can also read the response themselves, or throw.
public sealed class WitStreamEndedOverlappingReadCompilationTests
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
        namespace EndedOverlapFixture;
        internal static class Program
        {
            public static async Task<int> Main()
            {
                using var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                var url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/";
                using var client = new HttpClient();
                var name = Environment.GetEnvironmentVariable("CASE");
                if (name != "cancelled")
                {
                    // Nothing answers it: its token's timer ends it.
                    using var soon = new CancellationTokenSource(100);
                    try { client.Send(new HttpRequestMessage(HttpMethod.Get, url), soon.Token); } catch (OperationCanceledException) { }
                    (await server.AcceptTcpClientAsync()).Dispose();
                }

                var request = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                using var connection = await server.AcceptTcpClientAsync();
                var peer = connection.GetStream();
                var one = new byte[1];
                for (var last = 0; last != 0x0d0a0d0a; last = last << 8 | one[0]) { await peer.ReadExactlyAsync(one); }
                await peer.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 1600\r\n\r\nabcd"u8.ToArray());
                using var response = await request;
                using var body = await response.Content.ReadAsStreamAsync();
                Console.WriteLine(await Read(body));

                using var source = new CancellationTokenSource();
                var token = CancellationToken.None;
                switch (name)
                {
                    case "cancelled":
                        token = source.Token;
                        break;
                    case "disposed":
                        source.Token.Register(body.Dispose);
                        break;
                    case "read":
                        source.Token.Register(() =>
                        {
                            Console.WriteLine("callback: " + ReadNow(body));
                            _ = peer.WriteAsync("efghijklmnop"u8.ToArray());
                        });
                        break;
                    case "throws":
                        source.Token.Register(() => throw new TimeZoneNotFoundException());
                        break;
                }

                var first = Read(body, token);
                if (name == "cancelled") source.Cancel();
                else source.CancelAfter(200);
                Console.WriteLine("second: " + ReadNow(body));
                Console.WriteLine("first: " + await first);
                Console.WriteLine("next: " + (name == "cancelled" ? "-" : await Read(body)));
                return 0;
            }

            private static async Task<string> Read(Stream body, CancellationToken token = default)
            {
                var buffer = new byte[4];
                try { return Encoding.ASCII.GetString(buffer, 0, await body.ReadAsync(buffer, token)); }
                catch (Exception exception) { return Kind(exception); }
            }

            private static string ReadNow(Stream body)
            {
                var buffer = new byte[4];
                try { return Encoding.ASCII.GetString(buffer, 0, body.Read(buffer, 0, 4)); }
                catch (Exception exception) { return Kind(exception); }
            }

            private static string Kind(Exception exception) => exception switch
            {
                ObjectDisposedException => "disposed",
                OperationCanceledException => "cancelled",
                NotSupportedException => "refused",
                AggregateException { InnerException: TimeZoneNotFoundException } => "the callback's",
                _ => exception.ToString(),
            };
        }
        """;

    [Theory]
    [InlineData("cancelled", "second: disposed", "first: cancelled", "next: -")]
    [InlineData("disposed", "second: disposed", "first: disposed", "next: disposed")]
    [InlineData("read", "callback: refused", "second: ijkl", "first: efgh", "next: mnop")]
    [InlineData("throws", "second: the callback's", "first: disposed", "next: disposed")]
    public async Task ASynchronousReadEndsWithTheReadBeforeIt(string name, params string[] expected)
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, Source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Asynchronous);

        // Bounded from outside: a read that never ends blocks the program's only thread.
        (int ExitCode, string Output, string Error) run;
        using (ProcessExits.Scope(TimeSpan.FromSeconds(30)))
        {
            run = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
                assets.Root, "--env", $"CASE={name}", "-S", "inherit-network,http", component);
        }

        Assert.True(run.ExitCode == 0, $"exit code {run.ExitCode}: {run.Output}{run.Error}");
        Assert.Equal(string.Join('\n', ["abcd", .. expected, ""]), run.Output);
    }
}

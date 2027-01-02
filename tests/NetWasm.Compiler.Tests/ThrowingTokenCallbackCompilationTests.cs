// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Once a program has made a synchronous call, a token's timer runs its callbacks during the program's synchronous reads. A
// callback that throws ends the read with its exception, and the response with it, as does a token whose wait handle the
// program disposed. It ends a synchronous call the same way, and the calls after it work.
public sealed class ThrowingTokenCallbackCompilationTests
{
    private const string Source = """
        using System;
        using System.Net;
        using System.Net.Http;
        using System.Net.Sockets;
        using System.Text;
        using System.Threading;
        using System.Threading.Tasks;
        namespace ThrowingCallbackFixture;
        internal static class Program
        {
            public static async Task<int> Main()
            {
                using var client = new HttpClient();
                using var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                var url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/";
                // Nothing answers it: its token's timer ends it.
                using (var soon = new CancellationTokenSource(100))
                {
                    try { client.Send(new HttpRequestMessage(HttpMethod.Get, url), soon.Token); }
                    catch (OperationCanceledException) { Console.WriteLine("synchronous call: canceled"); }
                }

                using (var soon = new CancellationTokenSource(100))
                {
                    soon.Token.Register(static () => throw new InvalidOperationException());
                    try { client.Send(new HttpRequestMessage(HttpMethod.Get, url), soon.Token); }
                    catch (AggregateException exception) { Console.WriteLine("synchronous call: wrapped " + (exception.InnerException is InvalidOperationException)); }
                }

                (await server.AcceptTcpClientAsync()).Dispose();
                (await server.AcceptTcpClientAsync()).Dispose();
                await With("callback", client, server, url, static source => source.Token.Register(static () => throw new InvalidOperationException()));
                await With("wait handle", client, server, url, static source => source.Token.WaitHandle.Dispose());
                return 0;
            }

            private static async Task With(string name, HttpClient client, TcpListener server, string url, Action<CancellationTokenSource> prepare)
            {
                var request = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                using var connection = await server.AcceptTcpClientAsync();
                await Header(connection.GetStream());
                await connection.GetStream().WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 4004\r\n\r\nabcd"));
                using var response = await request;
                using var body = await response.Content.ReadAsStreamAsync();
                Console.WriteLine(name + ": " + await body.ReadAsync(new byte[4]));

                using var source = new CancellationTokenSource(100);
                prepare(source);
                try { Console.WriteLine("read: " + body.Read(new byte[4000], 0, 4000)); }
                catch (AggregateException exception) { Console.WriteLine("read: wrapped " + (exception.InnerException is InvalidOperationException)); }
                catch (ObjectDisposedException) { Console.WriteLine("read: disposed"); }

                try { Console.WriteLine("next read: " + await body.ReadAsync(new byte[4000])); }
                catch (ObjectDisposedException) { Console.WriteLine("next read: disposed"); }
            }

            private static async Task Header(NetworkStream stream)
            {
                var one = new byte[1];
                for (var last = 0; last != 0x0d0a0d0a; last = last << 8 | one[0]) { await stream.ReadExactlyAsync(one); }
            }
        }
        """;

    private const string Expected = """
        synchronous call: canceled
        synchronous call: wrapped True
        callback: 4
        read: wrapped True
        next read: disposed
        wait handle: 4
        read: disposed
        next read: disposed

        """;

    [Fact]
    public async Task ItsExceptionEndsTheSynchronousRead()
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

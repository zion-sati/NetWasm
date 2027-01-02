// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Net;
using System.Net.Sockets;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// What a canceled token or HttpClient's timeout does to a request, a response's body, a TLS handshake and a socket's calls:
// the call throws with the caller's token and the server sees its connection close, whenever the cancel comes. The expected
// lines are desktop .NET 11's on Linux for the same program.
public sealed class RequestCancellationCompilationTests
{
    private const string Source = """
        using System;
        using System.IO;
        using System.Net;
        using System.Net.Http;
        using System.Net.Security;
        using System.Net.Sockets;
        using System.Text;
        using System.Threading;
        using System.Threading.Tasks;
        namespace CancellationFixture;
        internal static class Program
        {
            private static readonly HttpClient Client = new();

            public static async Task<int> Main()
            {
                try
                {
                    await Run();
                    return 0;
                }
                catch (Exception exception)
                {
                    Console.WriteLine(exception);
                    return 1;
                }
            }

            private static async Task Run()
            {
                using var server = new TcpListener(IPAddress.Loopback, 0);
                server.Start();
                var url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/";
                Console.WriteLine("before: " + await Outcome(token => Client.GetAsync(url, token), before: true));
                await Request(server, url);
                await Body(server, url);
                await AtOnce(server, url);
                await Timeout(server, url);
                await Tls(server);
                await Sockets(server);
                Synchronous();
            }

            // Cancelled once the server has the request, which sees the connection close.
            private static async Task Request(TcpListener server, string url)
            {
                using var source = new CancellationTokenSource();
                var request = Client.GetAsync(url, source.Token);
                using var connection = await Received(server);
                source.Cancel();
                Console.WriteLine("during: " + await Ended(request, source.Token) + " " + await Closed(connection));
            }

            // The start of a body arrives and no more. A cancelled read ends the exchange, and later reads fail.
            private static async Task Body(TcpListener server, string url)
            {
                using var source = new CancellationTokenSource();
                var request = Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                using var connection = await Received(server);
                await Answer(connection, "Content-Length: 100", "abcd");
                using var response = await request;
                // The request was answered: its token no longer matters.
                await using var body = await response.Content.ReadAsStreamAsync();
                var buffer = new byte[16];
                var first = await body.ReadAsync(buffer);
                var pending = body.ReadAsync(buffer, source.Token).AsTask();
                source.Cancel();
                Console.WriteLine("body: " + first + " " + await Ended(pending, source.Token) + " " + await Closed(connection));
                try { Console.WriteLine("next read: " + await body.ReadAsync(buffer)); }
                catch (Exception exception) when (exception is IOException or ObjectDisposedException) { Console.WriteLine("next read: fails"); }

                using var other = new CancellationTokenSource();
                var text = Client.GetStringAsync(url, other.Token);
                using var second = await Received(server);
                await Answer(second, "Content-Length: 100", "abcd");
                await Task.Delay(50);
                other.Cancel();
                Console.WriteLine("buffered: " + await Ended(text, other.Token) + " " + await Closed(second));
            }

            // The host has the response, and the program cancels before it hears of it: a response the program gets is whole, and one
            // it does not get is not left open.
            private static async Task AtOnce(TcpListener server, string url)
            {
                for (var round = 0; round < 20; round++)
                {
                    using var source = new CancellationTokenSource();
                    var request = Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, source.Token);
                    using var connection = await Received(server);
                    await Answer(connection, "Connection: close\r\nContent-Length: 4", "abcd");
                    Thread.Sleep(round % 4 * 5);
                    source.Cancel();
                    try
                    {
                        using var response = await request;
                        if (await response.Content.ReadAsStringAsync() != "abcd") Console.WriteLine("at once: a broken response");
                    }
                    catch (OperationCanceledException) { }
                    if (await Closed(connection) != "closed") Console.WriteLine("at once: left open");
                }
                Console.WriteLine("at once: done");
            }

            private static async Task Timeout(TcpListener server, string url)
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(200) };
                var request = client.GetStringAsync(url);
                using var connection = await Received(server);
                try { await request; }
                catch (TaskCanceledException exception)
                {
                    Console.WriteLine("timeout: " + (exception.InnerException is TimeoutException) + " " + await Closed(connection));
                }
            }

            // Send blocks the program, whose other timers do not run meanwhile, and still ends: with nobody to answer, with a
            // body that nobody reads and with an answer that stops halfway.
            private static void Synchronous()
            {
                var silent = new TcpListener(IPAddress.Loopback, 0);
                silent.Start();
                var port = ((IPEndPoint)silent.LocalEndpoint).Port;
                Console.WriteLine("send, timeout: " + Sent(port, 0, false));
                Console.WriteLine("send, canceled: " + Sent(port, 0, true));
                Console.WriteLine("send, unread body: " + Sent(port, 32 << 20, false) + ", " + Sent(port, 32 << 20, true));
                var stalling = int.Parse(Environment.GetEnvironmentVariable("STALLING_PORT")!);
                Console.WriteLine("send, half an answer: " + Sent(stalling, 0, false) + ", " + Sent(stalling, 0, true));
                silent.Stop();
            }

            private static string Sent(int port, int length, bool withToken)
            {
                using var client = new HttpClient
                {
                    Timeout = withToken ? System.Threading.Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(200),
                };
                using var source = new CancellationTokenSource();
                if (withToken) source.CancelAfter(200);
                using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:" + port + "/")
                {
                    Content = new ByteArrayContent(new byte[length]),
                };
                try
                {
                    using var response = client.Send(request, source.Token);
                    return "answered";
                }
                catch (TaskCanceledException exception)
                {
                    return exception.InnerException is TimeoutException ? "timed out"
                        : exception.CancellationToken == source.Token ? "canceled" : "canceled with another token";
                }
                catch (Exception exception)
                {
                    return exception.GetType().Name + ": " + exception.Message;
                }
            }

            // A server that never answers the handshake.
            private static async Task Tls(TcpListener server)
            {
                using var source = new CancellationTokenSource();
                using var client = new TcpClient();
                await client.ConnectAsync((IPEndPoint)server.LocalEndpoint);
                using var connection = await server.AcceptTcpClientAsync();
                var ssl = new SslStream(client.GetStream());
                var handshake = ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "localhost" }, source.Token);
                await connection.GetStream().ReadExactlyAsync(new byte[1]);
                source.Cancel();
                Console.WriteLine("handshake: " + await Ended(handshake, source.Token));
                ssl.Dispose();
            }

            private static async Task Sockets(TcpListener server)
            {
                Console.WriteLine("accept: " + await Outcome(token => server.AcceptTcpClientAsync(token).AsTask()));
                using var client = new TcpClient();
                await client.ConnectAsync((IPEndPoint)server.LocalEndpoint);
                using var connection = await server.AcceptTcpClientAsync();
                var buffer = new byte[4];
                Console.WriteLine("receive: " + await Outcome(token => client.Client.ReceiveAsync(buffer, token).AsTask()));
                await connection.GetStream().WriteAsync(new byte[] { 5 });
                Console.WriteLine("received: " + await client.Client.ReceiveAsync(buffer));

                using var udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                udp.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                Console.WriteLine("receive from: " + await Outcome(token => udp.ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), token).AsTask()));
                await udp.SendToAsync(new byte[] { 1, 2 }, SocketFlags.None, udp.LocalEndPoint!);
                Console.WriteLine("received from: " + (await udp.ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0))).ReceivedBytes);

                // A listener whose queue is full leaves a connection waiting.
                var full = new IPEndPoint(IPAddress.Loopback, int.Parse(Environment.GetEnvironmentVariable("FULL_PORT")!));
                using var waiting = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                Console.WriteLine("connect: " + await Outcome(token => waiting.ConnectAsync(full, token).AsTask()));

                // The answer can come first.
                var canceled = 0;
                for (var attempt = 0; attempt < 20; attempt++)
                {
                    using var source = new CancellationTokenSource();
                    var lookup = Dns.GetHostAddressesAsync("localhost", source.Token);
                    source.Cancel();
                    if (await Ended(lookup, source.Token) == "canceled") canceled++;
                }
                Console.WriteLine("resolve: " + (canceled > 0 ? "canceled" : "never canceled"));
            }

            private static Task<string> Outcome(Func<CancellationToken, Task> start, bool before = false)
            {
                var source = new CancellationTokenSource();
                if (before) source.Cancel();
                var task = start(source.Token);
                source.Cancel();
                return Ended(task, source.Token);
            }

            private static async Task<string> Ended(Task task, CancellationToken token)
            {
                try
                {
                    await task;
                    return "completed";
                }
                catch (OperationCanceledException exception)
                {
                    return exception.CancellationToken == token ? "canceled" : "canceled with another token";
                }
                catch (Exception exception)
                {
                    return exception.GetType().Name + ": " + exception.Message;
                }
            }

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

            private static async Task Answer(TcpClient connection, string header, string body) =>
                await connection.GetStream().WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n" + header + "\r\n\r\n" + body));

            private static async Task<string> Closed(TcpClient connection)
            {
                using var limit = new CancellationTokenSource(10000);
                try { return await connection.Client.ReceiveAsync(new byte[16], limit.Token) == 0 ? "closed" : "sent more"; }
                catch (SocketException) { return "closed"; }
                catch (OperationCanceledException) { return "open"; }
            }
        }
        """;

    private const string Expected = """
        before: canceled
        during: canceled closed
        body: 4 canceled closed
        next read: fails
        buffered: canceled closed
        at once: done
        timeout: True closed
        handshake: canceled
        accept: canceled
        receive: canceled
        received: 1
        receive from: canceled
        received from: 2
        connect: canceled
        resolve: canceled
        send, timeout: timed out
        send, canceled: canceled
        send, unread body: timed out, canceled
        send, half an answer: timed out, canceled

        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelingEndsTheWorkAsDesktop(bool gcStress)
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, Source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Asynchronous, gcStress: gcStress);
        using var full = new FullListener();
        using var stalling = new StallingServer();

        var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
            assets.Root, "-S", "inherit-network,allow-ip-name-lookup,http,tls", "--env", $"FULL_PORT={full.Port}",
            "--env", $"STALLING_PORT={stalling.Port}", component);

        Assert.True(exitCode == 0, $"exit code {exitCode}: {output}{error}");
        Assert.Equal(Expected, output);
    }

    // Answers every request with the start of a body and leaves the connection open. An answer that came before the
    // request would be a protocol error to the client, so the request is read first.
    private sealed class StallingServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<TcpClient> _connections = [];
        private readonly Task _answers;

        public StallingServer()
        {
            _listener.Start();
            _answers = Answer();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        private async Task Answer()
        {
            try
            {
                while (true)
                {
                    var connection = await _listener.AcceptTcpClientAsync();
                    _connections.Add(connection);
                    try
                    {
                        await ReadHeader(connection.GetStream());
                        await connection.GetStream().WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 100\r\n\r\nabcd"u8.ToArray());
                    }
                    catch (IOException)
                    {
                        // The client gave up first.
                    }
                }
            }
            catch (Exception exception) when (exception is SocketException or InvalidOperationException)
            {
                // The test has ended: a waiting accept ends with either, and one that starts after Stop with the second.
            }
        }

        private static async Task ReadHeader(NetworkStream stream)
        {
            var last = 0;
            var one = new byte[1];
            while (last != 0x0d0a0d0a)
            {
                await stream.ReadExactlyAsync(one);
                last = last << 8 | one[0];
            }
        }

        public void Dispose()
        {
            _listener.Stop();
            _answers.Wait();
            foreach (var connection in _connections) connection.Dispose();
        }
    }

    // A listener whose queue is full, so a connection to it waits.
    private sealed class FullListener : IDisposable
    {
        private readonly Socket _listener = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        private readonly Socket[] _waiting = new Socket[4];

        public FullListener()
        {
            _listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            _listener.Listen(0);
            for (var index = 0; index < _waiting.Length; index++)
            {
                _waiting[index] = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
                try { _waiting[index].Connect(_listener.LocalEndPoint!); }
                catch (SocketException exception) when (exception.SocketErrorCode is SocketError.WouldBlock or SocketError.InProgress) { }
            }
        }

        public int Port => ((IPEndPoint)_listener.LocalEndPoint!).Port;

        public void Dispose()
        {
            foreach (var socket in _waiting) socket.Dispose();
            _listener.Dispose();
        }
    }
}

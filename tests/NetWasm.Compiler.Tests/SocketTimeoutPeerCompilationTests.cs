// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Socket.ReceiveTimeout and SendTimeout against a peer that answers late or reads slowly: the test's own
// (SocketTimeoutPeers), since the program's only thread waits meanwhile.
public sealed class SocketTimeoutPeerCompilationTests
{
    private const string PeersSource = """
        using System;
        using System.Diagnostics;
        using System.Net;
        using System.Net.Sockets;
        using System.Threading.Tasks;

        public static class Program
        {
            private static Socket Connect(char peer)
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(new IPEndPoint(IPAddress.Loopback, int.Parse(Environment.GetEnvironmentVariable("PEER_PORT")!)));
                socket.Send(new[] { (byte)peer });
                return socket;
            }

            // Reads the dripping peer to its end, with each receive's timeout from the caller.
            private static string Drip(Func<int, int> timeout, bool expectTimeouts)
            {
                using var socket = Connect('d');
                var buffer = new byte[64];
                var next = 0;
                var timedOut = 0;
                var ordered = true;
                for (var call = 0; ; call++)
                {
                    socket.ReceiveTimeout = timeout(call);
                    var count = socket.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
                    if (error == SocketError.TimedOut)
                    {
                        timedOut++;
                        continue;
                    }

                    if (error != SocketError.Success) return error.ToString();
                    if (count == 0) break;
                    for (var i = 0; i < count; i++) ordered &= buffer[i] == (byte)next++;
                }

                return $"{next} bytes, ordered {ordered}, timed out as expected {timedOut > 0 == expectTimeouts}";
            }

            public static async Task<int> Main()
            {
                // A byte ends a receive, so a peer that drips cannot hold one longer than its silence.
                Console.WriteLine($"dripping peer: {Drip(_ => 10_000, false)}");
                // Bytes keep arriving as a receive's time runs out: whichever comes first, none is lost.
                Console.WriteLine($"bytes at the deadline: {Drip(call => 1 + call % 30, true)}");
                using (var socket = Connect('c'))
                {
                    socket.ReceiveTimeout = 10_000;
                    Console.WriteLine($"peer closes first: {socket.Receive(new byte[8])}");
                }

                using (var socket = Connect('l'))
                {
                    socket.ReceiveTimeout = 200;
                    socket.ReceiveTimeout = 0;
                    var buffer = new byte[8];
                    Console.WriteLine($"timeout of 0: {socket.Receive(buffer)} {buffer[0]}");
                }

                using (var socket = Connect('l'))
                using (var stream = new NetworkStream(socket))
                {
                    stream.ReadTimeout = 200;
                    stream.ReadTimeout = System.Threading.Timeout.Infinite;
                    Console.WriteLine($"infinite timeout: {stream.ReadByte()}");
                }

                // As on desktop, a timeout is for the blocking calls only.
                using (var socket = Connect('l'))
                {
                    socket.ReceiveTimeout = 200;
                    var buffer = new byte[8];
                    Console.WriteLine($"asynchronous receive: {await socket.ReceiveAsync(buffer.AsMemory())} {buffer[0]}");
                }

                // A call's deadline ends with the call. One without a timeout, on another socket, waits past it: after a call that
                // timed out, and after one that succeeded, once its deadline has gone by.
                using (var timed = Connect('l'))
                using (var untimed = Connect('l'))
                {
                    timed.ReceiveTimeout = 200;
                    timed.Receive(new byte[8], 0, 8, SocketFlags.None, out var ended);
                    var buffer = new byte[8];
                    var count = untimed.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
                    Console.WriteLine($"no timeout after {ended}: {error} {count} {buffer[0]}");
                }

                using (var timed = Connect('w'))
                {
                    timed.ReceiveTimeout = 1_000;
                    timed.Send(new byte[] { 1 });
                    timed.Receive(new byte[8], 0, 8, SocketFlags.None, out var ended);
                    await Task.Delay(1_100);
                    using var untimed = Connect('l');
                    var buffer = new byte[8];
                    var count = untimed.Receive(buffer, 0, buffer.Length, SocketFlags.None, out var error);
                    Console.WriteLine($"no timeout after {ended}: {error} {count} {buffer[0]}");
                }

                // The timeout is for the whole send: a peer that reads a little at a time does not extend it. In pieces, since
                // Windows takes one large send whole, however little the peer reads, and then makes the next one wait.
                using (var socket = Connect('s'))
                {
                    socket.SendTimeout = 500;
                    var piece = new byte[1 << 20];
                    var error = SocketError.Success;
                    var elapsed = 0L;
                    for (var i = 0; i < 256 && error == SocketError.Success; i++)
                    {
                        var clock = Stopwatch.StartNew();
                        socket.Send(piece, 0, piece.Length, SocketFlags.None, out error);
                        elapsed = clock.ElapsedMilliseconds;
                    }

                    Console.WriteLine($"trickling reader: {error} {(elapsed >= 480 && elapsed < 2_500 ? "on time" : $"at {elapsed} ms")}");
                }

                // A peer that closes ends a waiting send with the connection's own error, and the connection. Which error is
                // the host's to say.
                using (var socket = Connect('c'))
                {
                    socket.SendTimeout = 20_000;
                    var piece = new byte[1 << 20];
                    var error = SocketError.Success;
                    var clock = Stopwatch.StartNew();
                    for (var i = 0; i < 256 && error == SocketError.Success; i++)
                    {
                        socket.Send(piece, 0, piece.Length, SocketFlags.None, out error);
                    }

                    var failed = error is not (SocketError.Success or SocketError.TimedOut) && clock.ElapsedMilliseconds < 10_000;
                    Console.WriteLine($"peer closes during a send: {(failed ? "failed" : $"{error} at {clock.ElapsedMilliseconds} ms")}, connected {socket.Connected}");
                }

                return 0;
            }
        }
        """;

    private const string PeersExpected = """
        dripping peer: 150 bytes, ordered True, timed out as expected True
        bytes at the deadline: 150 bytes, ordered True, timed out as expected True
        peer closes first: 0
        timeout of 0: 1 42
        infinite timeout: 42
        asynchronous receive: 1 42
        no timeout after TimedOut: Success 1 42
        no timeout after Success: Success 1 42
        trickling reader: TimedOut on time
        peer closes during a send: failed, connected False

        """;

    [Fact]
    public async Task ATimeoutHoldsAgainstASlowPeerAndLosesNoBytes()
    {
        using var peers = new SocketTimeoutPeers(smallBuffers: true);
        using var assets = TestAssets.Create();
        await SocketTimeoutPrograms.Run(assets, PeersSource, ManagedExecutableCompletionShape.Asynchronous, PeersExpected, "--env", $"PEER_PORT={peers.Port}");
    }

    // Every blocking transfer three times over: before the program has set any timeout, with timeouts set and taken back,
    // and within a timeout that does not run out. The peers (SocketTimeoutPeers) answer late and read late, so that the waits are real,
    // and the reader reports what it got.
    private const string TransfersSource = """
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.Net;
        using System.Net.Sockets;
        using System.Text;

        public static class Program
        {
            private static Socket Connect(params byte[] request)
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(new IPEndPoint(IPAddress.Loopback, int.Parse(Environment.GetEnvironmentVariable("PEER_PORT")!)));
                socket.Send(request);
                return socket;
            }

            // The peer answers each byte with the next number, 100 ms later.
            private static string Receives(Action<Socket> prepare)
            {
                using var socket = Connect((byte)'w');
                prepare(socket);
                var buffer = new byte[4];
                var lists = new List<ArraySegment<byte>> { new(buffer, 0, 1), new(buffer, 1, 3) };
                EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                byte question = 10;
                string Ask(Func<int> receive)
                {
                    var clock = Stopwatch.StartNew();
                    socket.Send(new[] { question });
                    var count = receive();
                    var right = count == 1 && buffer[0] == question + 1;
                    question += 10;
                    return !right ? $"{count} bytes, {buffer[0]}" : clock.ElapsedMilliseconds >= 70 ? "waited" : "did not wait";
                }

                return $"{Ask(() => socket.Receive(buffer))} {Ask(() => socket.Receive(buffer.AsSpan()))} {Ask(() => socket.Receive(lists))} " +
                    $"{Ask(() => socket.ReceiveFrom(buffer, ref remote))} {Ask(() => socket.ReceiveFrom(buffer.AsSpan(), ref remote))}";
            }

            // The peer sends this socket 1 and then 2, 100 ms apart.
            private static string Datagrams(Action<Socket> prepare)
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                prepare(socket);
                var port = ((IPEndPoint)socket.LocalEndPoint!).Port;
                var clock = Stopwatch.StartNew();
                using var peer = Connect((byte)'u', (byte)(port >> 8), (byte)port);
                var buffer = new byte[4];
                EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                var flags = SocketFlags.None;
                var first = $"{socket.ReceiveFrom(buffer, ref remote)} {buffer[0]}";
                var second = $"{socket.ReceiveMessageFrom(buffer, 0, buffer.Length, ref flags, ref remote, out _)} {buffer[0]}";
                var waited = clock.ElapsedMilliseconds >= 150;
                using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                prepare(sender);
                var sent = sender.SendTo(new byte[] { 3, 4 }, socket.LocalEndPoint!);
                return $"{first}, {second}, {(waited ? "waited" : "did not wait")}, {sent} sent, {socket.ReceiveFrom(buffer, ref remote)} {buffer[0]} {buffer[1]}";
            }

            // The peer starts to read after 300 ms. A piece, like the file, is whole runs of 0 to 250.
            private static string Sends(Action<Socket> prepare)
            {
                var clock = Stopwatch.StartNew();
                using var socket = Connect((byte)'b');
                prepare(socket);
                var piece = new byte[251 * 4096];
                for (var i = 0; i < piece.Length; i++) piece[i] = (byte)(i % 251);
                var lists = new List<ArraySegment<byte>> { new(piece, 0, 1), new(piece, 1, piece.Length - 1) };
                var sent = 0L;
                for (var i = 0; i < 3; i++)
                {
                    sent += socket.Send(piece);
                    sent += socket.Send(piece.AsSpan());
                    sent += socket.Send(lists);
                    sent += socket.SendTo(piece, socket.RemoteEndPoint!);
                }

                var waited = clock.ElapsedMilliseconds >= 250;
                socket.SendFile("/data/runs.bin");
                socket.Shutdown(SocketShutdown.Send);
                var answer = new byte[64];
                var length = 0;
                for (int count; (count = socket.Receive(answer, length, answer.Length - length, SocketFlags.None)) > 0;) length += count;
                return $"{sent} sent, {(waited ? "waited" : "did not wait")}, {Encoding.ASCII.GetString(answer, 0, length)}";
            }

            private static void All(string name, Action<Socket> prepare)
            {
                Console.WriteLine($"{name}: receives {Receives(prepare)}");
                Console.WriteLine($"{name}: datagrams {Datagrams(prepare)}");
                Console.WriteLine($"{name}: sends {Sends(prepare)}");
            }

            public static int Main()
            {
                All("no timeout yet", _ => { });
                All("timeout taken back", socket =>
                {
                    socket.ReceiveTimeout = 30;
                    socket.SendTimeout = 30;
                    socket.ReceiveTimeout = 0;
                    socket.SendTimeout = 0;
                });
                All("within the timeout", socket =>
                {
                    socket.ReceiveTimeout = 20_000;
                    socket.SendTimeout = 20_000;
                });
                return 0;
            }
        }
        """;

    private const string TransfersExpected = """
        no timeout yet: receives waited waited waited waited waited
        no timeout yet: datagrams 1 1, 1 2, waited, 2 sent, 2 3 4
        no timeout yet: sends 12337152 sent, waited, got 12537952 in order True
        timeout taken back: receives waited waited waited waited waited
        timeout taken back: datagrams 1 1, 1 2, waited, 2 sent, 2 3 4
        timeout taken back: sends 12337152 sent, waited, got 12537952 in order True
        within the timeout: receives waited waited waited waited waited
        within the timeout: datagrams 1 1, 1 2, waited, 2 sent, 2 3 4
        within the timeout: sends 12337152 sent, waited, got 12537952 in order True

        """;

    [Fact]
    public async Task EveryTransferWaitsForItsPeerWithoutATimeoutAndWithinOne()
    {
        using var peers = new SocketTimeoutPeers();
        using var assets = TestAssets.Create();
        var data = Path.Combine(assets.Directory, "data");
        Directory.CreateDirectory(data);
        // 200,800 bytes: more than one of SendFile's chunks.
        await File.WriteAllBytesAsync(Path.Combine(data, "runs.bin"),
            Enumerable.Range(0, 251 * 800).Select(i => (byte)(i % 251)).ToArray(), TestContext.Current.CancellationToken);

        await SocketTimeoutPrograms.Run(assets, TransfersSource, ManagedExecutableCompletionShape.Synchronous, TransfersExpected,
            "--env", $"PEER_PORT={peers.Port}", "--dir", $"{data}::/data");
    }
}

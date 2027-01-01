// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.Tests;

// A timeout that only the byte array form of SetSocketOption sets ends a receive too.
public sealed class SocketTimeoutBytesCompilationTests
{
    private const string Source = """
        using System;
        using System.Diagnostics;
        using System.Net;
        using System.Net.Sockets;

        public static class Program
        {
            public static int Main()
            {
                using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                listener.Listen(1);
                using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                client.Connect(listener.LocalEndPoint!);
                using var server = listener.Accept();
                // Seconds and microseconds, 64 bits each.
                var timeout = new byte[16];
                BitConverter.TryWriteBytes(timeout.AsSpan(8), 300_000L);
                client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout, timeout);
                var clock = Stopwatch.StartNew();
                try
                {
                    client.Receive(new byte[1]);
                }
                catch (SocketException exception)
                {
                    Console.WriteLine($"{exception.SocketErrorCode} {clock.ElapsedMilliseconds is >= 280 and < 2_300}");
                }

                return 0;
            }
        }
        """;

    [Fact]
    public Task ATimeoutGivenAsBytesEndsAReceive() =>
        SocketTimeoutPrograms.Run(Source, ManagedExecutableCompletionShape.Synchronous, "TimedOut True\n");
}

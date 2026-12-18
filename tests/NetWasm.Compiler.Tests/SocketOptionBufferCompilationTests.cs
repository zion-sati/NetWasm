// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Socket.GetSocketOption copies as much of an int option as the caller's buffer holds and reports that length, as
// desktop's getsockopt does; ReuseAddress takes exactly an int. Before, AcceptConnection wrote four bytes whatever the
// buffer's length: an empty buffer, which reaches the platform as a null pointer, had them written at address 0, and a
// shorter one had them written past its end. The expected lines are desktop .NET 10's on Linux for the same program
// without its last line, the address-0 probe, which only NetWasm can make.
public sealed class SocketOptionBufferCompilationTests
{
    private const string Source = """
        using System;
        using System.Net;
        using System.Net.Sockets;

        public static unsafe class Program
        {
            private static string Show(byte[] bytes) => "[" + string.Join(",", bytes) + "]";

            private static void Case(Socket socket, string name, SocketOptionName option, int size)
            {
                var buffer = new byte[size];
                buffer.AsSpan().Fill(0xEE);
                try
                {
                    socket.GetSocketOption(SocketOptionLevel.Socket, option, buffer);
                    Console.WriteLine($"{name} {size}: ok {Show(buffer)}");
                }
                catch (SocketException e)
                {
                    Console.WriteLine($"{name} {size}: {e.SocketErrorCode} {Show(buffer)}");
                }
                try
                {
                    Console.WriteLine($"{name} length {size}: ok {Show(socket.GetSocketOption(SocketOptionLevel.Socket, option, size))}");
                }
                catch (SocketException e)
                {
                    Console.WriteLine($"{name} length {size}: {e.SocketErrorCode}");
                }
            }

            public static int Main()
            {
                using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                listener.Listen();
                using var stream = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                stream.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                var low = *(int*)0;
                foreach (var size in new[] { 0, 1, 2, 4, 8 })
                {
                    Case(listener, "AcceptConnection", SocketOptionName.AcceptConnection, size);
                    Case(stream, "KeepAlive", SocketOptionName.KeepAlive, size);
                    Case(stream, "ReuseAddress", SocketOptionName.ReuseAddress, size);
                }
                Console.WriteLine(*(int*)0 == low ? "address 0 untouched" : "address 0 written");
                return 0;
            }
        }
        """;

    private const string Expected = """
        AcceptConnection 0: ok []
        AcceptConnection length 0: ok []
        KeepAlive 0: ok []
        KeepAlive length 0: ok []
        ReuseAddress 0: InvalidArgument []
        ReuseAddress length 0: InvalidArgument
        AcceptConnection 1: ok [1]
        AcceptConnection length 1: ok [1]
        KeepAlive 1: ok [0]
        KeepAlive length 1: ok [0]
        ReuseAddress 1: InvalidArgument [238]
        ReuseAddress length 1: InvalidArgument
        AcceptConnection 2: ok [1,0]
        AcceptConnection length 2: ok [1,0]
        KeepAlive 2: ok [0,0]
        KeepAlive length 2: ok [0,0]
        ReuseAddress 2: InvalidArgument [238,238]
        ReuseAddress length 2: InvalidArgument
        AcceptConnection 4: ok [1,0,0,0]
        AcceptConnection length 4: ok [1,0,0,0]
        KeepAlive 4: ok [0,0,0,0]
        KeepAlive length 4: ok [0,0,0,0]
        ReuseAddress 4: ok [1,0,0,0]
        ReuseAddress length 4: ok [1,0,0,0]
        AcceptConnection 8: ok [1,0,0,0,238,238,238,238]
        AcceptConnection length 8: ok [1,0,0,0]
        KeepAlive 8: ok [0,0,0,0,238,238,238,238]
        KeepAlive length 8: ok [0,0,0,0]
        ReuseAddress 8: InvalidArgument [238,238,238,238,238,238,238,238]
        ReuseAddress length 8: InvalidArgument
        address 0 untouched

        """;

    [Fact]
    public async Task OptionsAreCopiedIntoTheCallersBufferAsDesktop()
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, Source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Synchronous);

        var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
            assets.Root, "-S", "inherit-network", component);

        Assert.True(exitCode == 0, $"exit code {exitCode}: {error}\n{output}");
        Assert.Equal(Expected.ReplaceLineEndings("\n"), output);
    }
}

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

    // The bytes are what Linux has for the option: an int, or a structure for a timeout and for Linger. WASI has no Linger to
    // turn on, so the last line is NetWasm's alone.
    private const string BytesSource = """
        using System;
        using System.Net.Sockets;

        public static class Program
        {
            private static string Try(Func<string> action)
            {
                try { return action(); }
                catch (SocketException e) { return e.SocketErrorCode.ToString(); }
            }

            private static void Sizes(Socket socket, SocketOptionLevel level, SocketOptionName name, string label, params int[] sizes)
            {
                Console.Write(label);
                foreach (var size in sizes)
                {
                    var value = size < 0 ? null : new byte[size];
                    if (size > 0 && name != SocketOptionName.Linger) value[0] = 1;
                    Console.Write($" {size}:{Try(() => { socket.SetSocketOption(level, name, value); return "ok"; })}");
                }
                Console.WriteLine();
            }

            private static string Get(Socket socket, SocketOptionName name, int size)
            {
                var value = new byte[size];
                Array.Fill(value, (byte)0xCC);
                return Try(() => { socket.GetSocketOption(SocketOptionLevel.Socket, name, value); return Convert.ToHexString(value); });
            }

            private static void Timeout(Socket socket, long seconds, long microseconds)
            {
                var value = new byte[16];
                BitConverter.TryWriteBytes(value, seconds);
                BitConverter.TryWriteBytes(value.AsSpan(8), microseconds);
                var set = Try(() => { socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout, value); return "ok"; });
                Console.WriteLine($"{seconds},{microseconds} {set} {Get(socket, SocketOptionName.ReceiveTimeout, 16)}");
            }

            public static int Main()
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                foreach (var name in new[] { SocketOptionName.ReceiveTimeout, SocketOptionName.SendTimeout })
                {
                    Console.WriteLine($"{name} {Get(socket, name, 0)}/{Get(socket, name, 3)}/{Get(socket, name, 16)}/{Get(socket, name, 18)}");
                    Sizes(socket, SocketOptionLevel.Socket, name, name.ToString(), -1, 0, 1, 4, 15, 16, 20);
                    socket.SetSocketOption(SocketOptionLevel.Socket, name, 1500);
                    Console.WriteLine($"after 1500 {Convert.ToHexString(socket.GetSocketOption(SocketOptionLevel.Socket, name, 16))}");
                }
                Timeout(socket, 2, 500000);
                Timeout(socket, 0, 1);
                Timeout(socket, 1, -1);
                Timeout(socket, 1, 1000000);
                Timeout(socket, long.MaxValue, 0);
                Timeout(socket, 0, 0);
                Sizes(socket, SocketOptionLevel.Socket, SocketOptionName.KeepAlive, "KeepAlive", -1, 0, 1, 4, 8);
                Sizes(socket, SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, "ReuseAddress", -1, 0, 1, 4, 8);
                Sizes(socket, SocketOptionLevel.Tcp, SocketOptionName.NoDelay, "NoDelay", 0, 1, 4, 8);
                Sizes(socket, SocketOptionLevel.IP, SocketOptionName.IpTimeToLive, "TimeToLive", 0, 1, 2, 4, 8);
                Sizes(socket, SocketOptionLevel.Socket, SocketOptionName.Linger, "Linger", 0, 1, 4, 7, 8, 9);
                Console.WriteLine($"Linger {Get(socket, SocketOptionName.Linger, 0)}/{Get(socket, SocketOptionName.Linger, 5)}/{Get(socket, SocketOptionName.Linger, 10)}");
                try { socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Linger, new byte[] { 1, 0, 0, 0, 3, 0, 0, 0 }); }
                catch (PlatformNotSupportedException) { Console.WriteLine("an enabled Linger is not supported"); }
                return 0;
            }
        }
        """;

    private const string BytesExpected = """
        ReceiveTimeout /000000/00000000000000000000000000000000/00000000000000000000000000000000CCCC
        ReceiveTimeout -1:Fault 0:Fault 1:InvalidArgument 4:InvalidArgument 15:InvalidArgument 16:ok 20:ok
        after 1500 010000000000000020A1070000000000
        SendTimeout /000000/00000000000000000000000000000000/00000000000000000000000000000000CCCC
        SendTimeout -1:Fault 0:Fault 1:InvalidArgument 4:InvalidArgument 15:InvalidArgument 16:ok 20:ok
        after 1500 010000000000000020A1070000000000
        2,500000 ok 020000000000000020A1070000000000
        0,1 ok 0000000000000000E803000000000000
        1,-1 SocketError 0000000000000000E803000000000000
        1,1000000 SocketError 0000000000000000E803000000000000
        9223372036854775807,0 ok 00000000000000000000000000000000
        0,0 ok 00000000000000000000000000000000
        KeepAlive -1:Fault 0:Fault 1:InvalidArgument 4:ok 8:ok
        ReuseAddress -1:Fault 0:Fault 1:InvalidArgument 4:ok 8:InvalidArgument
        NoDelay 0:Fault 1:InvalidArgument 4:ok 8:ok
        TimeToLive 0:Fault 1:ok 2:ok 4:ok 8:ok
        Linger 0:Fault 1:InvalidArgument 4:InvalidArgument 7:InvalidArgument 8:ok 9:ok
        Linger /0000000000/0000000000000000CCCC
        an enabled Linger is not supported

        """;

    [Fact]
    public Task OptionsAreCopiedIntoTheCallersBufferAsDesktop() => PrintsAsDesktop(Source, Expected);

    [Fact]
    public Task OptionsGivenAsBytesAreReadAsDesktop() => PrintsAsDesktop(BytesSource, BytesExpected);

    private static async Task PrintsAsDesktop(string source, string expected)
    {
        using var assets = TestAssets.Create();
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, ManagedExecutableCompletionShape.Synchronous);

        var (exitCode, output, error) = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
            assets.Root, "-S", "inherit-network", component);

        Assert.True(exitCode == 0, $"exit code {exitCode}: {error}\n{output}");
        Assert.Equal(expected.ReplaceLineEndings("\n"), output);
    }
}

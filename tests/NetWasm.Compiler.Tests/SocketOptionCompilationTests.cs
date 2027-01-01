// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.Tests;

// Setting socket options over wasi:sockets in Wasmtime, and timeouts on a network of the program's own.
public sealed class SocketOptionCompilationTests
{
    // The options that are not timeouts, in a program that sets none. The library's setters go through Socket.SetOption and
    // the program's own through the public SetSocketOption; both must do what they did before timeouts, so this test
    // passes without them too. That includes the options the network does not know, which fail with ProtocolOption, an IPv6
    // socket's Ttl among them.
    private const string OptionsSource = """
        using System;
        using System.Net;
        using System.Net.Sockets;

        public static class Program
        {
            private static void Set(string name, Action set)
            {
                string outcome;
                try
                {
                    set();
                    outcome = "set";
                }
                catch (SocketException e)
                {
                    outcome = e.SocketErrorCode.ToString();
                }
                catch (PlatformNotSupportedException)
                {
                    outcome = "not supported here";
                }
                catch (ObjectDisposedException)
                {
                    outcome = "disposed";
                }
                catch (Exception e)
                {
                    outcome = "failed " + e.Message;
                }

                Console.WriteLine($"{name}: {outcome}");
            }

            public static int Main()
            {
                using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                Set("ExclusiveAddressUse", () => listener.ExclusiveAddressUse = true);
                Console.WriteLine($"reads {listener.ExclusiveAddressUse}");
                listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                listener.Listen(1);
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(listener.LocalEndPoint!);
                Set("DontFragment off", () => socket.DontFragment = false);
                Set("DontFragment on", () => socket.DontFragment = true);
                Set("MulticastLoopback off", () => socket.MulticastLoopback = false);
                Set("MulticastLoopback on", () => socket.MulticastLoopback = true);
                Set("EnableBroadcast off", () => socket.EnableBroadcast = false);
                Set("EnableBroadcast on", () => socket.EnableBroadcast = true);
                using var six = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);
                Set("IPv6 Ttl", () => six.Ttl = 64);
                Set("IPv6 MulticastLoopback off", () => six.MulticastLoopback = false);

                // UdpClient allows broadcasts itself when it is given the broadcast address, whatever the host then says.
                using var udp = new UdpClient(AddressFamily.InterNetwork);
                var before = udp.Client.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast);
                try
                {
                    udp.Connect(new IPEndPoint(IPAddress.Broadcast, 9));
                }
                catch (SocketException)
                {
                }

                Console.WriteLine($"UdpClient to the broadcast address: {before}, then {udp.Client.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast)}");

                Set("NoDelay by name", () => socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, 1));
                Set("KeepAlive by name", () => socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true));
                Console.WriteLine($"read {socket.NoDelay} {socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive)}");
                Set("DontFragment by name", () => socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.DontFragment, 0));
                Set("ReceiveLowWater by name", () => socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveLowWater, 1));
                // Timeouts' numbers at a level that has no timeouts.
                Set("ReceiveTimeout at IP", () => socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.ReceiveTimeout, 100));
                Set("SendTimeout at IP", () => socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.SendTimeout, 100));
                Console.WriteLine($"connected {socket.Connected}");

                six.Dispose();
                Set("closed, Ttl", () => six.Ttl = 64);
                Set("closed, by name", () => six.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, 1));
                return 0;
            }
        }
        """;

    private const string OptionsExpected = """
        ExclusiveAddressUse: set
        reads True
        DontFragment off: ProtocolOption
        DontFragment on: not supported here
        MulticastLoopback off: ProtocolOption
        MulticastLoopback on: not supported here
        EnableBroadcast off: set
        EnableBroadcast on: not supported here
        IPv6 Ttl: ProtocolOption
        IPv6 MulticastLoopback off: ProtocolOption
        UdpClient to the broadcast address: 0, then 1
        NoDelay by name: set
        KeepAlive by name: set
        read True 1
        DontFragment by name: ProtocolOption
        ReceiveLowWater by name: ProtocolOption
        ReceiveTimeout at IP: ProtocolOption
        SendTimeout at IP: ProtocolOption
        connected True
        closed, Ttl: disposed
        closed, by name: disposed

        """;

    [Fact]
    public Task OptionsThatAreNotTimeoutsDoWhatTheyDidBefore() =>
        SocketTimeoutPrograms.Run(OptionsSource, ManagedExecutableCompletionShape.Synchronous, OptionsExpected);

    // A platform's own network, written against the public INetwork, has no way to give up at a timeout. Setting one
    // fails as an OS without the option fails it, instead of leaving blocking calls to ignore it; an infinite timeout
    // is still accepted.
    private const string UntimedNetworkSource = """
        using System;
        using System.Net.Sockets;
        using System.Runtime.InteropServices.WebAssembly;

        [assembly: NetWasmPlatform(typeof(Program.UntimedPlatform))]

        public static class Program
        {
            public sealed class UntimedPlatform : WasiPlatform
            {
                public override INetwork Network => new UntimedNetwork();
            }

            // Opens and closes sockets and nothing else.
            private sealed class UntimedNetwork : PlatformNetwork
            {
                public override SocketError Open(AddressFamily family, SocketType type, ProtocolType protocol, out long socket)
                {
                    socket = 1;
                    return SocketError.Success;
                }

                public override void Close(long socket)
                {
                }
            }

            private static string Try(Action set)
            {
                try
                {
                    set();
                    return "set";
                }
                catch (SocketException e)
                {
                    return e.SocketErrorCode.ToString();
                }
            }

            public static int Main()
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                var receive = Try(() => socket.ReceiveTimeout = 300);
                var send = Try(() => socket.SendTimeout = 300);
                var infinite = Try(() =>
                {
                    socket.ReceiveTimeout = 0;
                    socket.SendTimeout = -1;
                });
                Console.WriteLine($"receive {receive}, send {send}, infinite {infinite}");
                return 0;
            }
        }
        """;

    [Fact]
    public Task ATimeoutOnANetworkThatCannotEnforceItIsUnsupported() =>
        SocketTimeoutPrograms.Run(UntimedNetworkSource, ManagedExecutableCompletionShape.Synchronous,
            "receive OperationNotSupported, send OperationNotSupported, infinite set\n");
}

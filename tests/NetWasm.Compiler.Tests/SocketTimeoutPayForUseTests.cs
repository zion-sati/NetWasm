// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A program that sets no timeout and doesn't call the public SetSocketOption does not carry what ends a transfer at one,
// even at O0, though it sets options by property and uses every kind of transfer; one that sets a timeout does.
// A hot-reload build is not one of these: it keeps the support (see WasiNetworkTimeouts.Shared).
public sealed class SocketTimeoutPayForUseTests
{
    private const string PayForUseSource = """
        using System.Net;
        using System.Net.Sockets;
        namespace SocketTimeoutPayForUse;

        public static class EntryPoint
        {
            public static int Untimed(int input)
            {
                using var client = new TcpClient { NoDelay = true, SendBufferSize = 65536, ReceiveBufferSize = 65536 };
                client.Connect(IPAddress.Loopback, input);
                var buffer = new byte[16];
                using var stream = client.GetStream();
                stream.Write(buffer, 0, buffer.Length);
                using var datagrams = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                EndPoint remote = new IPEndPoint(IPAddress.Loopback, input);
                datagrams.SendTo(buffer, remote);
                return stream.Read(buffer, 0, buffer.Length) + datagrams.ReceiveFrom(buffer, ref remote);
            }

            public static int Timed(int input)
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                socket.Connect(IPAddress.Loopback, input);
                socket.ReceiveTimeout = 100;
                return socket.Receive(new byte[16]);
            }
        }
        """;

    [Theory]
    [InlineData("Untimed", FinalWasmOptimization.O0, false)]
    [InlineData("Untimed", FinalWasmOptimization.Oz, false)]
    [InlineData("Timed", FinalWasmOptimization.O0, true)]
    [InlineData("Timed", FinalWasmOptimization.Oz, true)]
    public void OnlyAProgramThatSetsATimeoutCarriesItsWaits(string method, FinalWasmOptimization level, bool carried)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("SocketTimeoutPayForUse", PayForUseSource);
        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], "SocketTimeoutPayForUse.EntryPoint",
            method, [new("run", "SocketTimeoutPayForUse.EntryPoint", method)], Target: WasmTarget.Wasm32,
            Optimization: level,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        var types = result.Program.Methods.Values.Select(body => body.Method.DeclaringType.FullName)
            .Where(type => type?.Split('.')[^1] is "WasiNetworkTimeouts" or "TimedSocketTransfers" or "TimedSocketWaits" or "SocketDeadline")
            .Distinct().Order(StringComparer.Ordinal).ToArray();
        Assert.True(types.Length > 0 == carried, $"{method} at {level} carries {string.Join(", ", types)}");
    }
}

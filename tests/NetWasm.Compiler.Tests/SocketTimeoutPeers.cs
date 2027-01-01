// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NetWasm.Compiler.Tests;

// What each connection does is the first byte it gets: d sends 150 numbered bytes one at a time and closes, l sends one
// byte late, c sends nothing and closes, and s reads a little at a time. w answers each byte late with the next number, u
// sends two datagrams to the port in the next two bytes, and b starts to read late and reports what it read.
internal sealed class SocketTimeoutPeers : IDisposable
{
    private readonly CancellationTokenSource _stopped = new();
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Task _accepting;

    public SocketTimeoutPeers(bool smallBuffers = false)
    {
        // An accepted socket inherits a small buffer, so that a slow reader soon stops its sender.
        if (smallBuffers) _listener.Server.ReceiveBufferSize = 8192;
        _listener.Start();
        _accepting = Accept();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    private async Task Accept()
    {
        var peers = new List<Task>();
        try
        {
            while (true)
            {
                peers.Add(Serve(await _listener.AcceptSocketAsync(_stopped.Token)));
            }
        }
        catch (OperationCanceledException)
        {
        }

        await Task.WhenAll(peers);
    }

    private async Task Serve(Socket socket)
    {
        using (socket)
        {
            try
            {
                socket.NoDelay = true;
                var buffer = new byte[4096];
                await socket.ReceiveAsync(buffer.AsMemory(0, 1), _stopped.Token);
                switch ((char)buffer[0])
                {
                    case 'd':
                        for (var i = 0; i < 150; i++)
                        {
                            await Task.Delay(i % 25, _stopped.Token);
                            await socket.SendAsync(new[] { (byte)i }, _stopped.Token);
                        }

                        socket.Shutdown(SocketShutdown.Send);
                        break;
                    case 'l':
                        await Task.Delay(700, _stopped.Token);
                        buffer[0] = 42;
                        await socket.SendAsync(buffer.AsMemory(0, 1), _stopped.Token);
                        break;
                    case 'c':
                        await Task.Delay(100, _stopped.Token);
                        break;
                    case 's':
                        while (await socket.ReceiveAsync(buffer, _stopped.Token) != 0)
                        {
                            await Task.Delay(20, _stopped.Token);
                        }

                        break;
                    case 'w':
                        while (await socket.ReceiveAsync(buffer.AsMemory(0, 1), _stopped.Token) != 0)
                        {
                            await Task.Delay(100, _stopped.Token);
                            buffer[0]++;
                            await socket.SendAsync(buffer.AsMemory(0, 1), _stopped.Token);
                        }

                        break;
                    case 'u':
                        await socket.ReceiveAsync(buffer.AsMemory(0, 2), _stopped.Token);
                        var program = new IPEndPoint(IPAddress.Loopback, (buffer[0] << 8) | buffer[1]);
                        using (var datagrams = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                        {
                            for (var i = 1; i <= 2; i++)
                            {
                                await Task.Delay(100, _stopped.Token);
                                buffer[0] = (byte)i;
                                await datagrams.SendToAsync(buffer.AsMemory(0, 1), program, _stopped.Token);
                            }
                        }

                        break;
                    case 'b':
                        await Task.Delay(300, _stopped.Token);
                        var received = 0L;
                        var ordered = true;
                        for (int count; (count = await socket.ReceiveAsync(buffer, _stopped.Token)) != 0; received += count)
                        {
                            for (var i = 0; i < count; i++) ordered &= buffer[i] == (byte)((received + i) % 251);
                        }

                        await socket.SendAsync(Encoding.ASCII.GetBytes($"got {received} in order {ordered}"), _stopped.Token);
                        break;
                }
            }
            catch (Exception e) when (e is OperationCanceledException or SocketException)
            {
                // The test ended, or the program closed the connection with bytes unread.
            }
        }
    }

    public void Dispose()
    {
        _stopped.Cancel();
        _accepting.GetAwaiter().GetResult();
        _listener.Dispose();
        _stopped.Dispose();
    }
}

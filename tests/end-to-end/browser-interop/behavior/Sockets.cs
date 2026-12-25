// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

#if HOST_BEHAVIOR_SERVICES
using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices.JavaScript;
using System.Threading;
using System.Threading.Tasks;

// What a program gets of the services no page, worker or Node.js module has: sockets and terminals.
public static class Sockets
{
    [JSExport("refusedSockets")]
    public static async Task<string> Refused()
    {
        var answers = "";
        async Task Try(Func<Task> connect)
        {
            try { await connect(); answers += "connected "; }
            catch (SocketException error) { answers += error.SocketErrorCode + " "; }
            catch (WebSocketException) { answers += "WebSocketException "; }
            catch (PlatformNotSupportedException) { answers += "PlatformNotSupportedException "; }
        }

        await Try(async () => { using var client = new TcpClient(); await client.ConnectAsync(IPAddress.Loopback, 1); });
        await Try(() => { using var client = new UdpClient(0); return Task.CompletedTask; });
        await Try(() => Dns.GetHostAddressesAsync("example.com"));
        await Try(async () => { using var client = new ClientWebSocket(); await client.ConnectAsync(new Uri("wss://127.0.0.1:1"), CancellationToken.None); });
        await Try(async () => { using var tls = new SslStream(new MemoryStream()); await tls.AuthenticateAsClientAsync("example.com"); });
        return answers.TrimEnd();
    }

    [JSExport("redirected")]
    public static string Redirected() => $"{Console.IsInputRedirected} {Console.IsOutputRedirected} {Console.IsErrorRedirected}";
}
#endif

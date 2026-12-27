// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Hosting;

/// <summary>
/// Does what the server says, and does not outlive it: a generator, an analyzer or a task may never return, and need not look at
/// whether it should stop.
/// </summary>
internal sealed class ServerSession(IServerReader server, ISessionHost host, TimeProvider clock, TextWriter log) : IServerSession
{
    // An edit that takes longer is left as if the process had been killed.
    private static readonly TimeSpan AfterTheServer = TimeSpan.FromSeconds(5);

    private readonly IServerReader _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly ISessionHost _host = host ?? throw new ArgumentNullException(nameof(host));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly TextWriter _log = log ?? throw new ArgumentNullException(nameof(log));

    public async Task RunAsync()
    {
        var messages = Channel.CreateUnbounded<ServerMessage>();
        var reading = _server.ReadAsync(messages.Writer);
        var hosting = _host.RunAsync(messages.Reader);
        await Task.WhenAny(hosting, reading).ConfigureAwait(false);
        try
        {
            await hosting.WaitAsync(AfterTheServer, _clock).ConfigureAwait(false);
        }
        catch (TimeoutException) when (!hosting.IsCompleted)
        {
            _log.WriteLine($"The server ended, and what it had asked for still ran {AfterTheServer.TotalSeconds} s later.");
        }
    }
}

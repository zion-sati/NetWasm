// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Listens on a pipe. While one client is served, the next can already connect and wait.</summary>
internal sealed class PipeListener : IConnectionListener
{
    private readonly string _name;
    private readonly IPipeCreator _pipes;
    private NamedPipeServerStream _next;
    private Task _connected;

    public PipeListener(string name, IPipeCreator pipes)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        _name = name;
        _pipes = pipes ?? throw new ArgumentNullException(nameof(pipes));
        (_next, _connected) = Listen(first: true);
    }

    public Stream? Accept(TimeSpan limit)
    {
        if (Task.WaitAny([_connected], limit) < 0) return null;
        var (client, connected) = (_next, _connected.IsCompletedSuccessfully);
        // While the one before is still there, so the name stays ours.
        (_next, _connected) = Listen(first: false);
        if (connected) return client;
        // It was refused, or is gone again.
        client.Dispose();
        return null;
    }

    public void Dispose() => _next.Dispose();

    private (NamedPipeServerStream Pipe, Task Connected) Listen(bool first)
    {
        var pipe = _pipes.Create(_name, first);
        return (pipe, pipe.WaitForConnectionAsync());
    }
}

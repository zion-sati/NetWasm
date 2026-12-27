// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.IO.Pipes;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class PipeConnector : IPipeConnector
{
    public Stream? Connect(string name, TimeSpan limit)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
        try
        {
            pipe.Connect(limit);
            return pipe;
        }
        // UnauthorizedAccessException: another user made it.
        catch (Exception exception) when (exception is IOException or TimeoutException or UnauthorizedAccessException)
        {
            pipe.Dispose();
            return null;
        }
    }
}

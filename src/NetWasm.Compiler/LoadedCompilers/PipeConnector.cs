// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class PipeConnector : IPipeConnector
{
    public Stream? Connect(string name, TimeSpan limit)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        // On Windows a pipe's server may otherwise act as the user who connects.
        var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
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

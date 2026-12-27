// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Net.Sockets;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>A socket's file has a path of about a hundred bytes at most, so a long folder for temporary files leaves no room for one.</summary>
internal sealed class PipeNameChecker(IPipeFileLocator files) : IPipeNameChecker
{
    private readonly IPipeFileLocator _files = files ?? throw new ArgumentNullException(nameof(files));

    public bool Check(string name)
    {
        if (_files.Locate(name) is not { } path) return true;
        try
        {
            // Knows the limit of the system it runs on.
            _ = new UnixDomainSocketEndPoint(path);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}

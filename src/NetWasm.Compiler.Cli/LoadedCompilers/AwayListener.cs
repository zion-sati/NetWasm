// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Waits in a folder of its own and is back in the project's afterwards. On Windows nobody can rename or delete the working folder
/// of a process. One that was renamed meanwhile ends the loaded compiler, whose project is gone.
/// </summary>
internal sealed class AwayListener(IConnectionListener listener, string folder) : IConnectionListener
{
    private readonly IConnectionListener _listener = listener ?? throw new ArgumentNullException(nameof(listener));
    private readonly string _folder = folder ?? throw new ArgumentNullException(nameof(folder));

    public Stream? Accept(TimeSpan limit)
    {
        var project = Environment.CurrentDirectory;
        Environment.CurrentDirectory = _folder;
        try
        {
            return _listener.Accept(limit);
        }
        finally
        {
            Environment.CurrentDirectory = project;
        }
    }

    public void Dispose() => _listener.Dispose();
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>For Linux and macOS: there the folder a process works in moves along when it is renamed, and the process with it.</summary>
internal sealed class ProjectFolderChecker(Func<string> current) : IProjectFolderChecker
{
    private readonly Func<string> _current = current ?? throw new ArgumentNullException(nameof(current));

    public bool Check(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        try
        {
            return _current() == folder;
        }
        // It was deleted.
        catch (IOException)
        {
            return false;
        }
    }
}

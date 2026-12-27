// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Opens the pipe as the file it is on Windows, which refuses one of another user and finds none of a name that nobody has. The
/// loaded compiler makes its next pipe before it gives one away, so its name is there as long as it listens.
/// </summary>
internal sealed class WindowsPipeFinder(string folder) : IPipeFinder
{
    // Of this machine's pipes.
    public const string Folder = @"\\.\pipe\";

    private readonly string _folder = folder ?? throw new ArgumentNullException(nameof(folder));

    public bool IsThere(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        try
        {
            File.OpenHandle(_folder + name, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite).Dispose();
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        // Refused, or somebody else is connected to each one.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}

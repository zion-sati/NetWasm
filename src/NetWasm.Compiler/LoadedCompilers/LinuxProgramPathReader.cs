// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

// .NET takes it from the files a process has in memory, and one that was started a moment ago has none yet.
internal sealed class LinuxProgramPathReader : IProgramPathReader
{
    // Added to the path of a program whose file was replaced or deleted while it runs.
    private const string Deleted = " (deleted)";

    public string? Read(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        // It is told only of this user's processes.
        if (new FileInfo($"/proc/{process.Id}/exe").LinkTarget is { } path)
            return path.EndsWith(Deleted, StringComparison.Ordinal) ? path[..^Deleted.Length] : path;
        return HasEnded(process.Id) ? throw new InvalidOperationException("The process has ended.") : null;
    }

    // It stays until its parent asks about it. Its state follows its name, which may have any character in it.
    private static bool HasEnded(int id)
    {
        try
        {
            var state = File.ReadAllText($"/proc/{id}/stat");
            return state.AsSpan(state.LastIndexOf(')') + 1).TrimStart() is ['Z' or 'X', ..];
        }
        // Hidden from this user, or gone in between.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

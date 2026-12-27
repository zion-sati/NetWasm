// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class RunningProcessReader : IRunningProcessReader
{
    // Linux adds it to the path of a program whose file was replaced or deleted while it runs.
    private const string Deleted = " (deleted)";

    public RunningProcess? Read(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            // One that ended and that its parent has not asked about yet has none, and neither has a part of the kernel.
            if (Program(process) is not { } program) return null;
            return new(id, process.StartTime.ToUniversalTime(), program.EndsWith(Deleted, StringComparison.Ordinal) ? program[..^Deleted.Length] : program);
        }
        // None has the number, it ended in between, or it is another user's.
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    // On Linux .NET takes it from the files a process has in memory, and one that was started a moment ago has none yet.
    private static string? Program(Process process) =>
        OperatingSystem.IsLinux() ? new FileInfo($"/proc/{process.Id}/exe").LinkTarget : process.MainModule?.FileName;
}

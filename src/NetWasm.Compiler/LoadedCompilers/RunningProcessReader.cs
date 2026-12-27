// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.ComponentModel;
using System.Diagnostics;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>For Linux and macOS.</summary>
internal sealed class RunningProcessReader(IProgramPathReader programs) : IRunningProcessReader
{
    private readonly IProgramPathReader _programs = programs ?? throw new ArgumentNullException(nameof(programs));

    public RunningProcess? Read(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return new(id, process.StartTime.ToUniversalTime(), Program(process));
        }
        // None has the number, it ended in between, or it is another user's.
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    // It still runs if its program's file was deleted, for which macOS may give no path.
    private string? Program(Process process)
    {
        try
        {
            return _programs.Read(process);
        }
        catch (Win32Exception)
        {
            return null;
        }
    }
}

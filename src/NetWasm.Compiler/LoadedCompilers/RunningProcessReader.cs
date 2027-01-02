// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.ComponentModel;
using System.Diagnostics;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>For Linux and macOS.</summary>
internal sealed class RunningProcessReader(IProgramPathReader programs, IProcessStartReader starts) : IRunningProcessReader
{
    private readonly IProgramPathReader _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly IProcessStartReader _starts = starts ?? throw new ArgumentNullException(nameof(starts));

    public RunningProcess? Read(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            var (start, program) = (Start(process), Program(process));
            // One that ended in between has no start either. Then this throws.
            if (start is null) Process.GetProcessById(id).Dispose();
            return new(id, start, program);
        }
        // None has the number, or it ended in between.
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // macOS tells it only of this user's processes, and Linux may hide those of others.
    private DateTime? Start(Process process)
    {
        try
        {
            return _starts.Read(process);
        }
        catch (Win32Exception)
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

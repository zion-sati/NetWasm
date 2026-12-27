// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.ComponentModel;
using System.Diagnostics;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Waits on the process itself, for Windows: there one that is ending has no program to read any more while its files are
/// still open. Elsewhere one that ended stays until its parent asks about it, which nobody may do.
/// </summary>
internal sealed class ProcessHandleExitWaiter : IProcessExitWaiter
{
    public bool Wait(RunningProcess process, TimeSpan limit)
    {
        ArgumentNullException.ThrowIfNull(process);
        try
        {
            using var running = Process.GetProcessById(process.Id);
            return !process.StartedAt(running.StartTime.ToUniversalTime()) || running.WaitForExit(limit > TimeSpan.Zero ? limit : TimeSpan.Zero);
        }
        // None has the number, it ended in between, or it is another user's.
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return true;
        }
    }
}

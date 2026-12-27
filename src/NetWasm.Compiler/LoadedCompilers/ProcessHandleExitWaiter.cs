// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.Versioning;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Waits on the process itself, for Windows, which says that one ended only after it closed all it had open: its files and its
/// working folder are free then. A process has its exit code earlier, and .NET takes it for ended from there on. Elsewhere one that
/// ended stays until its parent asks about it, which nobody may do.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class ProcessHandleExitWaiter : IProcessExitWaiter
{
    public bool Wait(RunningProcess process, TimeSpan limit)
    {
        ArgumentNullException.ThrowIfNull(process);
        using var running = NativeWindowsProcesses.OpenProcess(NativeWindowsProcesses.WaitAndRead, inherits: false, process.Id);
        // None has the number, or it is another user's.
        if (running.IsInvalid) return true;
        // Another one has it now.
        if (NativeWindowsProcesses.GetProcessTimes(running, out var started, out _, out _, out _) && !process.StartedAt(DateTime.FromFileTimeUtc(started))) return true;
        var milliseconds = (uint)Math.Clamp(limit.TotalMilliseconds, 0, int.MaxValue);
        return NativeWindowsProcesses.WaitForSingleObject(running, milliseconds) == NativeWindowsProcesses.Ended;
    }
}

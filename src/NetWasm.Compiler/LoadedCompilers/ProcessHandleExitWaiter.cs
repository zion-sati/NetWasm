// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Waits on the process itself, for Windows, which says that one ended only after it closed all it had open: its files and its
/// working folder are free then. A process has its exit code earlier, and .NET takes it for ended from there on. Elsewhere one that
/// ended stays until its parent asks about it, which nobody may do.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class ProcessHandleExitWaiter(TimeProvider clock) : IProcessExitWaiter
{
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(50);

    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public bool Wait(RunningProcess process, TimeSpan limit)
    {
        ArgumentNullException.ThrowIfNull(process);
        var start = _clock.GetTimestamp();
        while (true)
        {
            using var running = NativeWindowsProcesses.OpenProcess(NativeWindowsProcesses.WaitAndRead, inherits: false, process.Id);
            if (!running.IsInvalid) return Wait(running, process, limit - _clock.GetElapsedTime(start));
            // Otherwise none has the number. One that this user may not open can only be looked for.
            if (Marshal.GetLastPInvokeError() != NativeWindowsProcesses.AccessDenied) return true;
            if (_clock.GetElapsedTime(start) >= limit) return false;
            Thread.Sleep(Look);
        }
    }

    private static bool Wait(SafeProcessHandle running, RunningProcess process, TimeSpan limit)
    {
        // Another one has it now.
        if (NativeWindowsProcesses.GetProcessTimes(running, out var started, out _, out _, out _) && !process.StartedAt(DateTime.FromFileTimeUtc(started))) return true;
        var milliseconds = (uint)Math.Clamp(limit.TotalMilliseconds, 0, int.MaxValue);
        return NativeWindowsProcesses.WaitForSingleObject(running, milliseconds) == NativeWindowsProcesses.Ended;
    }
}

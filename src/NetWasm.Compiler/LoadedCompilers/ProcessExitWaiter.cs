// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class ProcessExitWaiter(IRunningProcessReader processes, TimeProvider clock) : IProcessExitWaiter
{
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(20);

    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public bool Wait(RunningProcess process, TimeSpan limit)
    {
        ArgumentNullException.ThrowIfNull(process);
        var start = _clock.GetTimestamp();
        while (_processes.Read(process.Id) is { } running && running.MayBe(process))
        {
            if (_clock.GetElapsedTime(start) >= limit) return false;
            Thread.Sleep(Look);
        }
        return true;
    }
}

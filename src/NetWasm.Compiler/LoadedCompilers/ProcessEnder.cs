// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.ComponentModel;
using System.Diagnostics;

namespace NetWasm.Compiler.LoadedCompilers;

/// <param name="withChildren">Whether all that it started end too.</param>
internal sealed class ProcessEnder(IRunningProcessReader processes, bool withChildren = false) : IProcessEnder
{
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));

    public void End(RunningProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        try
        {
            using var running = Process.GetProcessById(process.Id);
            if (_processes.Read(process.Id)?.IsCertainly(process) == true) running.Kill(withChildren);
        }
        // It ended in between, or it or a child may not be ended: whoever waits for its exit sees which.
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception or AggregateException)
        {
        }
    }
}

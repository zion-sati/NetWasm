// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.ComponentModel;

namespace NetWasm.Hosting.Build.HotReload;

internal sealed class RunningProcessFinder(IProcessExitReader exits) : IRunningProcessFinder
{
    private readonly IProcessExitReader _exits = exits ?? throw new ArgumentNullException(nameof(exits));

    public bool IsRunning(int processId)
    {
        try
        {
            return !_exits.HasExited(processId);
        }
        // None has the ID, it ended in between, or it is another user's: IDs are given again, soonest after a restart of the
        // machine. This user's `dotnet watch` runs none of them.
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }
}

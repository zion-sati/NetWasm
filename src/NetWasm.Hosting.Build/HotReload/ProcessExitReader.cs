// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;

namespace NetWasm.Hosting.Build.HotReload;

internal sealed class ProcessExitReader : IProcessExitReader
{
    public bool HasExited(int processId)
    {
        using var process = Process.GetProcessById(processId);
        return process.HasExited;
    }
}

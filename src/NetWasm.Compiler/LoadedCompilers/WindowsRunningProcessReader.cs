// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.Versioning;

namespace NetWasm.Compiler.LoadedCompilers;

[SupportedOSPlatform("windows")]
internal sealed class WindowsRunningProcessReader(IWindowsProcessOpener opener) : IRunningProcessReader
{
    private const int LongestPath = 32768;

    private readonly IWindowsProcessOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));

    public RunningProcess? Read(int id)
    {
        using var process = _opener.Open(id, out var refused);
        if (process.IsInvalid) return refused ? new(id, null, null) : null;
        // One that ended keeps its number while anybody still has it open.
        if (NativeWindowsProcesses.WaitForSingleObject(process, 0) == NativeWindowsProcesses.Ended) return null;
        var path = new char[LongestPath];
        var length = (uint)path.Length;
        // One that is ending may have no program any more while its files are still open.
        return new(id,
            NativeWindowsProcesses.GetProcessTimes(process, out var started, out _, out _, out _) ? DateTime.FromFileTimeUtc(started) : null,
            NativeWindowsProcesses.QueryFullProcessImageNameW(process, 0, path, ref length) ? new(path, 0, (int)length) : null);
    }
}

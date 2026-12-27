// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.Versioning;

namespace NetWasm.Compiler.LoadedCompilers;

[SupportedOSPlatform("windows")]
internal sealed class WindowsRunningProcessReader : IRunningProcessReader
{
    private const int LongestPath = 32768;

    public RunningProcess? Read(int id)
    {
        using var process = NativeWindowsProcesses.OpenProcess(NativeWindowsProcesses.WaitAndRead, inherits: false, id);
        // None has the number, or it is another user's.
        if (process.IsInvalid) return null;
        // One that ended keeps its number while anybody still has it open.
        if (NativeWindowsProcesses.WaitForSingleObject(process, 0) == NativeWindowsProcesses.Ended) return null;
        var path = new char[LongestPath];
        var length = (uint)path.Length;
        return NativeWindowsProcesses.GetProcessTimes(process, out var started, out _, out _, out _) &&
            NativeWindowsProcesses.QueryFullProcessImageNameW(process, 0, path, ref length)
            ? new(id, DateTime.FromFileTimeUtc(started), new(path, 0, (int)length))
            : null;
    }
}

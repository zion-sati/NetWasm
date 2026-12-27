// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// The functions of Windows for a process whose number is known. .NET finds none once a process has its exit code, which is before
/// its files are closed, and has no program for one that was started a moment ago.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class NativeWindowsProcesses
{
    // To wait for its end, and to read its times and its program.
    public const uint WaitAndRead = 0x0010_0000 | 0x1000;
    public const uint Ended = 0;
    // The process runs, and this one may not open it.
    public const int AccessDenied = 5;

    [DllImport("kernel32", ExactSpelling = true, SetLastError = true)]
    public static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherits, int id);

    // The times count from the year 1601, in steps of 100 ns.
    [DllImport("kernel32", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetProcessTimes(SafeProcessHandle process, out long started, out long ended, out long kernel, out long user);

    [DllImport("kernel32", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, [Out] char[] path, ref uint length);

    [DllImport("kernel32", ExactSpelling = true)]
    public static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
}

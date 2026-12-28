// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace NetWasm.Compiler.LoadedCompilers;

[SupportedOSPlatform("windows")]
internal sealed class WindowsProcessOpener : IWindowsProcessOpener
{
    public SafeProcessHandle Open(int id, out bool refused)
    {
        var process = NativeWindowsProcesses.OpenProcess(NativeWindowsProcesses.WaitAndRead, inherits: false, id);
        refused = process.IsInvalid && Marshal.GetLastPInvokeError() == NativeWindowsProcesses.AccessDenied;
        return process;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Win32.SafeHandles;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IWindowsProcessOpener
{
    // An invalid handle if it is not opened. The process runs all the same if that was refused; otherwise none has the number.
    SafeProcessHandle Open(int id, out bool refused);
}

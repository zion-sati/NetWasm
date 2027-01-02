// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IProcessStartReader
{
    // In UTC. Throws Win32Exception if the system does not tell it, and InvalidOperationException if the process has ended.
    DateTime Read(Process process);
}

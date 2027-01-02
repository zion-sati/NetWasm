// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;

namespace NetWasm.Compiler.LoadedCompilers;

// For macOS.
internal sealed class ModuleProgramPathReader : IProgramPathReader
{
    public string? Read(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        return process.MainModule?.FileName;
    }
}

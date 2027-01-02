// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;

namespace NetWasm.FastEdits.Checks;

internal sealed class ProcessModuleReader : INativeModuleReader
{
    public ImmutableArray<string> Read()
    {
        using var process = Process.GetCurrentProcess();
        return [.. process.Modules.Cast<ProcessModule>().Select(static module => module.FileName)];
    }
}

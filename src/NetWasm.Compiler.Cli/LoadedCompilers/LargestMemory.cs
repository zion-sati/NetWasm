// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// The most memory that this process has had. A loaded compiler needs far more while it compiles an edit than between two, and the
/// next one starts only where there is room for that.
/// </summary>
internal static class LargestMemory
{
    public static long OfThisProcess()
    {
        using var process = Process.GetCurrentProcess();
        // macOS has no number for the most, and says 0.
        return Math.Max(process.PeakWorkingSet64, process.WorkingSet64);
    }
}

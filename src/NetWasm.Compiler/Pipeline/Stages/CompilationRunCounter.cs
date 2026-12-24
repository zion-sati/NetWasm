// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationRunCounter : ICompilationRunCounter
{
    public void Count(CompilationRun run, string counter, long value)
    {
        ArgumentNullException.ThrowIfNull(run);
        run.Metrics?.Counters.Count(counter, value);
    }
}

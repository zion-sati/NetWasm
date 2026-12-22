// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationStageStarter : ICompilationStageStarter
{
    public void Start(CompilationRun run, string stage, CompilerMetricStage measured)
    {
        ArgumentNullException.ThrowIfNull(run);
        run.Stage = stage;
        run.Metrics?.Stages.Start(measured);
    }
}

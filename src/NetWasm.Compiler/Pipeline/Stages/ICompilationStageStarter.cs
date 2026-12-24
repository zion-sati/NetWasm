// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Pipeline.Stages;

/// <summary>Starts a run's next stage: the one a failure is reported at, and what its time is measured as.</summary>
internal interface ICompilationStageStarter
{
    void Start(CompilationRun run, string stage, CompilerMetricStage measured);
}

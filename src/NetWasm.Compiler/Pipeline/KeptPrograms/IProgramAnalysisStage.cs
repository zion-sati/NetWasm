// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>The program a compile lays out and emits: analyzed whole, or the last compile's with the edited methods analyzed.</summary>
internal interface IProgramAnalysisStage
{
    ReachableProgram Analyze(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared);
}

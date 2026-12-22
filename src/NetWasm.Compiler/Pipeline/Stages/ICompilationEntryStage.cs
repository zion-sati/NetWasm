// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface ICompilationEntryStage
{
    // The compile's entry point, exports and settings.
    CompilationPreparation Prepare(CompilationRun run, ProgramMetadata metadata);
}

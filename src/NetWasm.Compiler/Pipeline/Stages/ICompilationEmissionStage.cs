// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface ICompilationEmissionStage
{
    EmittedCompilation Emit(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared, AnalyzedCompilation analyzed,
        CompilationLayouts layouts, CompiledUnitState? units, EarlyCutoffEmission? cutoff);
}

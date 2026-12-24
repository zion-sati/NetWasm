// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface ICompilationKeeper
{
    // Records the compile's inputs and keeps the compile for the next to patch.
    void Keep(CompilerOptions options, CompilationInputObservation? inputs, EarlyCutoffEmission? cutoff, CompiledUnitState? units,
        ReachableProgram program, ModuleCompilationResult module, RuntimeTypeSymbolTable typeSymbols);
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IProgramLowerer
{
    // The program's methods structured for emission; those whose units the compile reuses only as outlines.
    WasmMethodLoweringResult Lower(ReachableProgram program, CompilationPreparation preparation, CompilerOptions options,
        CompiledUnitState? units, ISymbolFormatter symbols);
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IEmissionRequestBuilder
{
    // What the module's emission is asked, but for the program's sidecars.
    WasmEmissionRequest Build(MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program,
        ManagedLayoutSnapshot layouts, CompilerOptions options, WasmMethodLoweringResult lowering, CompiledUnitState? units);
}

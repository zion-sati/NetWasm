// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>Leaves the module of a program that starts by itself as it was emitted.</summary>
internal sealed class StartingModulePlacer : IModulePlacer
{
    public PlacedModule Place(WasmModuleEmissionResult emission, ManagedLayoutSnapshot layouts, CompiledUnitState? units, ProgramTypeNames? names) =>
        new(emission);
}

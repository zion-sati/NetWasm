// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IModulePlacer
{
    PlacedModule Place(WasmModuleEmissionResult emission, ManagedLayoutSnapshot layouts, CompiledUnitState? units, ProgramTypeNames? names);
}

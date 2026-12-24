// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Places the program's own function imports from firstIndex.
internal interface IFunctionImportPlacer
{
    FunctionImportPlan Place(WasmEmissionRequest request, int firstIndex);
}

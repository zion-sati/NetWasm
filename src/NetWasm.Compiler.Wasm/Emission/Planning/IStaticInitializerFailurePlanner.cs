// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IStaticInitializerFailurePlanner
{
    // The data plan, with what the module keeps for a static initializer that throws; `functionIndex` is free for its function.
    ModuleDataPlan Plan(ModuleDataPlan data, int functionIndex, WasmEmissionRequest request);
}

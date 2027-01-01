// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// A static initializer of a barebones module cannot throw, so there is no failure to keep.
internal sealed class NoStaticInitializerFailures : IStaticInitializerFailurePlanner
{
    public ModuleDataPlan Plan(ModuleDataPlan data, int functionIndex, WasmEmissionRequest request) => data;
}

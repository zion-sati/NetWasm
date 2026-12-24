// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IEmissionPolicySelector
{
    // The request with the emission choices the optimization settings make.
    WasmEmissionRequest Select(WasmEmissionRequest request, WasmOptimizationSettings settings);
}

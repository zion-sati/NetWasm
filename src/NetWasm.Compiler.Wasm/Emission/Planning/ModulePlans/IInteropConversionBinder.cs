// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Binds the interop plan to the conversions its boundaries call, and to whether its exports offer JavaScript errors back.
internal interface IInteropConversionBinder
{
    InteropImportPlan Bind(InteropImportPlan interop, WasmEmissionRequest request, FunctionIndexMap indices);
}

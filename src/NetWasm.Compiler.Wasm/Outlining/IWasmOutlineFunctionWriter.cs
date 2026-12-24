// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining;

internal interface IWasmOutlineFunctionWriter
{
    // The region's function.
    WasmFunctionDefinition Write(WasmBody body, WasmFunctionType parent, WasmOutlinePlan plan, string name);
}

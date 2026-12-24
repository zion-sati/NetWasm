// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining;

internal interface IWasmOutlineFunctionTypePlanner
{
    // The type of the region's function: it takes the inputs, and returns the body's results when the region returns,
    // then the outputs, then the way's number when there is more than one way out.
    WasmFunctionType Plan(WasmBody body, WasmFunctionType parent, WasmOutlinePlan plan);
}

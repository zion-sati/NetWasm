// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Outlining;

internal interface IWasmFunctionOutliner
{
    // Moves each region the selector finds into a function of its own, which the region's function calls in its place,
    // and appends those functions past every other function, in the order of the functions and regions they come from.
    void Outline(List<WasmFunctionDefinition> functions, int importedFunctionCount, IWasmOutlineRegionSelector selector);
}

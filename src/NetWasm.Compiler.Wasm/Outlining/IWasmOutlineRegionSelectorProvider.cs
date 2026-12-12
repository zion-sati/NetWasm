// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Outlining;

internal interface IWasmOutlineRegionSelectorProvider
{
    // The selector of a module's regions, or null when none of its functions can hold one.
    IWasmOutlineRegionSelector? Create(IReadOnlyList<WasmFunctionDefinition> functions, int importedFunctionCount);
}

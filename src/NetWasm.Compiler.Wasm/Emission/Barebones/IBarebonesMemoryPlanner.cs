// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal interface IBarebonesMemoryPlanner
{
    // The memory the module needs for what its functions keep on the shadow stack and for its static data, which ends at
    // staticDataEnd.
    WasmModuleMemory Plan(IReadOnlyList<WasmFunctionDefinition> functions, int staticDataEnd);
}

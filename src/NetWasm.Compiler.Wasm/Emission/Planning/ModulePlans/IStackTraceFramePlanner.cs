// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Plans the stack trace frames of the methods the module defines.
internal interface IStackTraceFramePlanner
{
    StackTraceMethodPlan Plan(WasmEmissionRequest request, ManagedDefinitionOrder definitions);
}

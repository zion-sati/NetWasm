// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Allocates the defined functions' indices, which follow the imports'.
internal interface IFunctionIndexAllocator
{
    FunctionIndexAllocation Allocate(FunctionImportPlan imports, DefinedFunctions functions);
}

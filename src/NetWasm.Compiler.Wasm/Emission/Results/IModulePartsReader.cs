// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Results;

internal interface IModulePartsReader
{
    ModuleParts Read(WasmModulePlan plan, ModuleDataPlan data, IReadOnlyList<WasmFunctionImport> imports, IReadOnlyList<WasmFunctionDefinition> functions);
}

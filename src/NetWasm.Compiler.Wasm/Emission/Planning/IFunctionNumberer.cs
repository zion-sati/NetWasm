// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IFunctionNumberer
{
    // The index each planned function has in the running program, by its index in the module: empty where the module
    // starts by itself, whose functions keep theirs.
    ImmutableDictionary<int, int> Number(WasmModulePlan plan, ModuleDataPlan data, ProgramNumbers numbers);
}

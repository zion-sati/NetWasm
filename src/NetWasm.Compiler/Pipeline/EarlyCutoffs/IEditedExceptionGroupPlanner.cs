// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedExceptionGroupPlanner
{
    // The exception groups the edited methods have now, or why they need a full compile. Filters are the numbers of their filters. Without
    // a ledger the groups must be the last compile's.
    CutoffFinding<EditedExceptionGroups> Plan(WrittenMethods written, WasmMethodLoweringResult lowering, UnitStore store,
        ITypeLayoutProvider types, IReadOnlyDictionary<ExceptionClauseKey, int> filters, PatchLedger? ledger);
}

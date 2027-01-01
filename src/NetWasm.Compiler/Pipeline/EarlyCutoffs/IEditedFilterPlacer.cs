// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedFilterPlacer
{
    // Gives the filters of the written methods numbers and functions, or says why they need a full compile. Running are those of the
    // last full compile, by name. A build that takes no edits has no ledger, and no place for a filter.
    CutoffFinding<EditedFilters> Place(WrittenMethods written, WasmMethodLoweringResult lowering, ProgramNumbers numbers, PatchLedger? ledger);
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedStaticDataPlanner
{
    // Lays out the static data the edited methods name that the last compile has no answer for. Without a ledger, none is.
    CutoffFinding<EditedStaticData> Plan(EditedMethods analyzed, PatchLedger? ledger, UnitPlans plans, UnitAnswers last,
        ProgramMetadataServices metadata, WasmTarget target);
}

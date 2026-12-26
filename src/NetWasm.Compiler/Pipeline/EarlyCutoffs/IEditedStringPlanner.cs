// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedStringPlanner
{
    // Lays out the edited methods' literals that the last compile has no answer for. Without a ledger, none is.
    CutoffFinding<EditedStrings> Plan(EditedMethods analyzed, PatchLedger? ledger, UnitAnswers last, WasmTarget target);
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedStaticFieldPlanner
{
    // Gives storage to the edited methods' static fields that the last compile has no answer for, where storage is all they need.
    CutoffFinding<EditedStaticFields> Plan(EditedMethods analyzed, PatchLedger ledger, UnitPlans plans, UnitAnswers last, ProgramMetadataServices metadata);
}

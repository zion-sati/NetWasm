// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IServedPatchPlanner
{
    // The patch of an edit whose last compile left room for what edits add (the ledger). The options name the whole module there is.
    CutoffFinding<ServedPatch> Plan(CompilerOptions options, KeptCompilation kept, KeptSymbolNames names, EditedMethodPatch edit, PatchLedger ledger);
}

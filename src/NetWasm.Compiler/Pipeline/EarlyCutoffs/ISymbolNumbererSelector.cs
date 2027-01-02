// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface ISymbolNumbererSelector
{
    // How an edit's symbols are numbered in a build that has the ledger, or none.
    ISymbolNumberer Select(PatchLedger? ledger);
}

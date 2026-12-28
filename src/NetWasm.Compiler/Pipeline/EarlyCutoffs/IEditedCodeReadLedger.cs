// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Adds to a ledger the methods whose code an edit's analysis read for a caller.</summary>
internal interface IEditedCodeReadLedger
{
    PatchLedger Extend(PatchLedger ledger, EarlyCutoffRequest request, EditedMethods analyzed);
}

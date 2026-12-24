// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The last compile's symbols as the current sources name them, and where stack traces are written, its numbering of them.
/// </summary>
internal sealed record KeptSymbolNames(SymbolRenaming Renaming, EarlyCutoffStackTraces? StackTraces);

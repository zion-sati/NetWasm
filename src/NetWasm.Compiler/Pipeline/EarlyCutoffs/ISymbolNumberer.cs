// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface ISymbolNumberer
{
    // The last compile's symbols for the current sources, or why its numbering cannot serve them.
    CutoffFinding<EarlyCutoffStackTraces> Number(SymbolNumberingRequest request, IMethodRepository methods, ISymbolFormatter symbols);
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Names the symbols the way they were numbered (ISymbolNumbererSelector): numbers that edits gave out come with their ledger.
internal sealed class SelectedSymbolRenamingPlanner(ISymbolRenamingPlanner full, ISymbolRenamingPlanner appending) : ISymbolRenamingPlanner
{
    private readonly ISymbolRenamingPlanner _full = full ?? throw new ArgumentNullException(nameof(full));
    private readonly ISymbolRenamingPlanner _appending = appending ?? throw new ArgumentNullException(nameof(appending));

    public SymbolRenaming? Plan(KeptCompilationFacts facts, EarlyCutoffStackTraces stackTraces)
    {
        ArgumentNullException.ThrowIfNull(stackTraces);
        return (stackTraces.Ledger is null ? _full : _appending).Plan(facts, stackTraces);
    }
}

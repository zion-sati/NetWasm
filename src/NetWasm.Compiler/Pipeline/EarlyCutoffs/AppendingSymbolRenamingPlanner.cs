// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Gives a hot-reload build only the names the edit changed. Its build ID follows from the last one and those names: it tells
// builds apart, and what a clean build would call this one does not matter to a program that goes on running.
internal sealed class AppendingSymbolRenamingPlanner(ISymbolBuildIdCalculator buildIds, ISymbolSidecarEditor sidecars) : ISymbolRenamingPlanner
{
    private readonly ISymbolBuildIdCalculator _buildIds = buildIds ?? throw new ArgumentNullException(nameof(buildIds));
    private readonly ISymbolSidecarEditor _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));

    public SymbolRenaming? Plan(KeptCompilationFacts facts, EarlyCutoffStackTraces stackTraces)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(stackTraces);
        if (facts.MethodSymbols is not { Length: >= SymbolSidecarWriter.HeaderSize } methodSymbols ||
            facts.TypeSymbols is not { Length: >= SymbolSidecarWriter.HeaderSize } typeSymbols)
            return null;
        if (stackTraces.Renamed.IsEmpty) return SymbolRenaming.None(facts);
        var from = Encoding.Unicode.GetBytes(new SymbolSidecarView(methodSymbols).BuildId);
        var to = _buildIds.Calculate([.. from], stackTraces.Renamed);
        return new(facts with
        {
            TypeSymbols = _sidecars.Edit(typeSymbols, to, []),
            MethodSymbols = _sidecars.Edit(methodSymbols, to, stackTraces.Renamed),
        }, new(from, Encoding.Unicode.GetBytes(to)));
    }
}

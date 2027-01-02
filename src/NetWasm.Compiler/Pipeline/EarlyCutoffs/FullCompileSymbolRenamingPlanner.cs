// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Names the symbols and takes the build ID as a full compile does.
internal sealed class FullCompileSymbolRenamingPlanner(
    ISymbolBuildIdCalculator buildIds,
    ISymbolSidecarWriter sidecars) : ISymbolRenamingPlanner
{
    private readonly ISymbolBuildIdCalculator _buildIds = buildIds ?? throw new ArgumentNullException(nameof(buildIds));
    private readonly ISymbolSidecarWriter _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));

    public SymbolRenaming? Plan(KeptCompilationFacts facts, EarlyCutoffStackTraces stackTraces)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(stackTraces);
        var symbols = stackTraces.Symbols;
        if (facts.MethodSymbols is not { Length: >= SymbolSidecarWriter.HeaderSize } methodSymbols ||
            facts.TypeSymbols is not { Length: >= SymbolSidecarWriter.HeaderSize } typeSymbols)
            return null;
        const int idBytes = SymbolSidecarWriter.BuildIdLength * sizeof(char);
        var from = Encoding.Unicode.GetString(methodSymbols, 8, idBytes);
        ImmutableArray<SymbolSidecarEntry> entries = [.. symbols.Select(symbol => new SymbolSidecarEntry(symbol.Id, [symbol.Name]))];
        if (_sidecars.Write(SymbolSidecarKind.Method, from, entries).Bytes.AsSpan().SequenceEqual(methodSymbols))
            return SymbolRenaming.None(facts);
        if (facts.TypeSymbolsDigest is not { } digest) return null;
        var to = _buildIds.Calculate([.. digest], symbols);
        var renamedTypes = (byte[])typeSymbols.Clone();
        Encoding.Unicode.GetBytes(to, renamedTypes.AsSpan(8, idBytes));
        return new(facts with
        {
            TypeSymbols = renamedTypes,
            MethodSymbols = _sidecars.Write(SymbolSidecarKind.Method, to, entries).Bytes,
        }, new(Encoding.Unicode.GetBytes(from), Encoding.Unicode.GetBytes(to)));
    }
}

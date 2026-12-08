// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline;

/// <summary>
/// The last compile's symbols sidecars named as the current sources name its methods' lines, and
/// the build ID taken again over those names, as a full compile takes it. A line that moved, with
/// the symbols numbered alike, changes no code: only the method-symbols sidecar, the build ID it
/// shares with the type-symbols sidecar, and the module's copy of the ID in its sidecar
/// descriptor. <see cref="Moved"/> is false when every name is the last compile's.
/// </summary>
internal sealed class SymbolRenaming
{
    private readonly byte[]? _from;
    private readonly byte[]? _to;

    private SymbolRenaming(KeptCompilationFacts facts, byte[]? from, byte[]? to)
    {
        Facts = facts;
        _from = from;
        _to = to;
    }

    public KeptCompilationFacts Facts { get; }

    public bool Moved => _from is not null;

    public static SymbolRenaming None(KeptCompilationFacts facts) => new(facts, null, null);

    // The renaming, or null when names changed and the last compile kept no type names' digest (a compile kept by an
    // earlier nwc) or no sidecars to take the build ID again over.
    public static SymbolRenaming? Of(KeptCompilationFacts facts, ImmutableArray<WasmStackTraceSymbol> symbols,
        ISymbolBuildIdCalculator buildIds, ISymbolSidecarWriter sidecars)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(buildIds);
        ArgumentNullException.ThrowIfNull(sidecars);
        if (facts.MethodSymbols is not { Length: >= SymbolSidecarWriter.HeaderSize } methodSymbols ||
            facts.TypeSymbols is not { Length: >= SymbolSidecarWriter.HeaderSize } typeSymbols)
            return null;
        const int idBytes = SymbolSidecarWriter.BuildIdLength * sizeof(char);
        var from = Encoding.Unicode.GetString(methodSymbols, 8, idBytes);
        ImmutableArray<SymbolSidecarEntry> entries = [.. symbols.Select(symbol => new SymbolSidecarEntry(symbol.Id, [symbol.Name]))];
        if (sidecars.Write(SymbolSidecarKind.Method, from, entries).Bytes.AsSpan().SequenceEqual(methodSymbols))
            return None(facts);
        if (facts.TypeSymbolsDigest is not { } digest) return null;
        var to = buildIds.Calculate([.. digest], symbols);
        var renamedTypes = (byte[])typeSymbols.Clone();
        Encoding.Unicode.GetBytes(to, renamedTypes.AsSpan(8, idBytes));
        return new(facts with
        {
            TypeSymbols = renamedTypes,
            MethodSymbols = sidecars.Write(SymbolSidecarKind.Method, to, entries).Bytes,
        }, Encoding.Unicode.GetBytes(from), Encoding.Unicode.GetBytes(to));
    }

    // The module with its sidecar descriptor's build ID renamed; the module itself when nothing moved or nothing in
    // the program reads the descriptor (the ID is not in it); null when the ID is in it more than once.
    public byte[]? Apply(byte[] module)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (_from is null || _to is null) return module;
        var at = module.AsSpan().IndexOf(_from);
        if (at < 0) return module;
        if (module.AsSpan(at + 1).IndexOf(_from) >= 0) return null;
        var renamed = (byte[])module.Clone();
        _to.CopyTo(renamed.AsSpan(at));
        return renamed;
    }
}

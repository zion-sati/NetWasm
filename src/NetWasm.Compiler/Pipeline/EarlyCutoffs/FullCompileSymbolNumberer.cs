// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// Numbers the symbols as a full compile would, so the last compile's numbering holds only while an edit moves nothing but
/// where in its own body its locations start: any other difference (a symbol, or which symbols a method's locations take)
/// gives other methods other symbols.
/// </summary>
internal sealed class FullCompileSymbolNumberer : ISymbolNumberer
{
    public CutoffFinding<EarlyCutoffStackTraces> Number(SymbolNumberingRequest request, IMethodRepository methods, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(symbols);
        // A compile with no symbols kept no numbering.
        if (request.Kept.Plans.StackTraces is not { } numbering) return Changed();
        var table = StackTraceSymbolTable.Build(
            [.. numbering.DirectMethodIds.OrderBy(pair => pair.Value)
                .Select(pair => (pair.Key, symbols.Format(methods.GetMethod(pair.Key))))],
            [.. numbering.ConstructedMethodIds.OrderBy(pair => pair.Value)
                .Select(pair => new NamedConstructedMethod(pair.Key, numbering.ConstructedDefinitions[pair.Key],
                    symbols.Format(methods.GetMethod(numbering.ConstructedDefinitions[pair.Key]))))],
            request.Locations);
        if (StackTraceSymbolTable.Fingerprint(table.Symbols, table.LocationSymbols) != numbering.Table) return Changed();
        var locations = ImmutableDictionary.CreateBuilder<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>();
        foreach (var method in request.Edited)
        {
            if (!numbering.DirectMethodIds.TryGetValue(method, out var id)) continue;
            var found = table.LocationSymbols.TryGetValue(id, out var symbolsOf);
            locations[new(method, null, new(ProgramNumberKind.TracedMethod, id))] = new(found, symbolsOf);
        }
        return new EarlyCutoffStackTraces(table.Symbols, locations.ToImmutable());
    }

    private static CutoffFinding<EarlyCutoffStackTraces> Changed() =>
        CutoffFinding<EarlyCutoffStackTraces>.Blocked("the stack-trace symbols changed");
}

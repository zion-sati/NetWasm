// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// Numbers a hot-reload build's symbols from where the last compile left them, since the running program's code names them
/// by number: an unedited method's keep their numbers and take the lines the sources give them now, and an edited method's
/// locations take symbols of its own (IEditedSymbolPlanner). A method an edit adds takes the next. Only the edit's methods
/// and those of changed assemblies are looked at.
/// </summary>
internal sealed class AppendingSymbolNumberer(
    ISymbolSidecarReader sidecars,
    IEditedSymbolPlanner edited,
    IMovedLineNamer moved,
    IStackTraceMethodClassifier shown) : ISymbolNumberer
{
    private readonly ISymbolSidecarReader _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));
    private readonly IEditedSymbolPlanner _edited = edited ?? throw new ArgumentNullException(nameof(edited));
    private readonly IMovedLineNamer _moved = moved ?? throw new ArgumentNullException(nameof(moved));
    private readonly IStackTraceMethodClassifier _shown = shown ?? throw new ArgumentNullException(nameof(shown));

    public CutoffFinding<EarlyCutoffStackTraces> Number(SymbolNumberingRequest request, IMethodRepository methods, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(symbols);
        var kept = request.Kept;
        if (kept.Plans.StackTraces is not { } numbering || kept.Facts.MethodSymbols is not { Length: >= SymbolSidecarWriter.HeaderSize } sidecar)
            return CutoffFinding<EarlyCutoffStackTraces>.Blocked("the last compile kept no stack-trace symbols");
        var before = _sidecars.Read(sidecar);
        // By ID; IDs start at 1.
        var names = new List<string?> { null };
        foreach (var symbol in before)
        {
            while (names.Count < symbol.Id) names.Add(null);
            names.Add(symbol.Name);
        }
        var ledger = kept.Facts.PatchLedger!.Symbols ?? new(names.Count, []);
        while (names.Count < ledger.NextId) names.Add(null);

        var changed = request.Changes.Assemblies.Where(static assembly => assembly.Change != AssemblyInputChange.Unchanged)
            .Select(static assembly => assembly.Name).ToHashSet(StringComparer.Ordinal);
        var editedMethods = request.Edited.Concat(request.Appended.Select(static method => method.Definition)).ToHashSet();
        var appended = ledger.Appended.ToDictionary(static method => method.Method, static method => method.Symbol);
        foreach (var method in request.Appended.Where(method => !appended.ContainsKey(method)).Order())
        {
            var definition = methods.GetMethod(method.Definition);
            // Its body is its own: an edit adds no runtime-async method.
            var isShown = _shown.IsShown(definition, ImmutableHashSet<EntityKey>.Empty);
            appended.Add(method, isShown ? names.Count : null);
            if (isShown) names.Add(method.Constructed ?? symbols.Format(definition));
        }
        var held = ledger.Methods.ToDictionary(static method => method.Method);
        var locations = ImmutableDictionary.CreateBuilder<int, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>();
        foreach (var (id, definition) in numbering.DirectMethodIds.Select(static method => (method.Value, method.Key))
            .Concat(numbering.ConstructedMethodIds.Select(method => (method.Value, numbering.ConstructedDefinitions[method.Key])))
            .Concat(appended.Where(static method => method.Value is not null).Select(static method => (method.Value!.Value, method.Key.Definition)))
            .Where(method => changed.Contains(method.Item2.Assembly.Name) || editedMethods.Contains(method.Item2)).OrderBy(static method => method.Value))
        {
            var now = request.Locations.GetValueOrDefault(definition, []);
            var own = held.GetValueOrDefault(id) ?? new(id, Emitted(kept.Units.Answers, id), [], []);
            if (editedMethods.Contains(definition))
            {
                held[id] = _edited.Plan(own, now, names);
                locations[id] = new(!now.IsEmpty, now.IsEmpty ? default : held[id].Locations);
            }
            else if (!_moved.TryName(own, now, names))
            {
                return CutoffFinding<EarlyCutoffStackTraces>.Blocked($"{names[id]} has its lines at other places of the same code");
            }
        }
        var after = names.Select(static (name, id) => (name, id)).Where(static symbol => symbol.name is not null)
            .Select(static symbol => new WasmStackTraceSymbol(symbol.id, symbol.name!)).ToImmutableArray();
        return new EarlyCutoffStackTraces(after, locations.ToImmutable())
        {
            Renamed = [.. after.Except(before)],
            Ledger = new(names.Count, [.. held.Values.OrderBy(static method => method.Method)])
            {
                Appended = [.. appended.Select(static method => new AppendedMethodSymbol(method.Key, method.Value))
                    .OrderBy(static method => method.Method)],
            },
            AppendedMethods = appended.ToImmutableDictionary(),
        };
    }

    // The symbols the method's code took in the last full compile; none for one that asked for none.
    private static ImmutableArray<StackTraceLocationSymbol> Emitted(UnitAnswers answers, int method)
    {
        var key = method.ToString(CultureInfo.InvariantCulture);
        return answers.Holds(UnitQueryKind.StackTraceLocationSymbols, key) &&
            answers.Get<UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>(UnitQueryKind.StackTraceLocationSymbols, key) is { Found: true } found
            ? found.Value
            : [];
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Exceptions;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class StackTraceMethodPlanBuilder(
    IMethodRepository methods,
    ISymbolFormatter symbols,
    IExceptionFieldLayoutResolver exceptionFields,
    ITypeLayoutProvider typeLayouts,
    IStackTraceMethodClassifier shown,
    IStackTraceTableBuilderFactory tables) : IStackTraceMethodPlanBuilder
{
    private readonly IStackTraceMethodClassifier _shown = shown ?? throw new ArgumentNullException(nameof(shown));
    private readonly IStackTraceTableBuilderFactory _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    public StackTraceMethodPlan Build(
        bool enabled,
        ImmutableArray<EntityKey> directMethods,
        ImmutableArray<StackTraceConstructedMethod> constructedMethods,
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>
            sourceLocations,
        StackTraceNumbers? running)
    {
        if (!enabled)
        {
            return StackTraceMethodPlan.Disabled;
        }

        var compiled = directMethods.Concat(constructedMethods.Select(method => method.DefinitionKey)).ToHashSet();
        var shownMethods = directMethods
            .Select(methods.GetMethod)
            .Where(method => _shown.IsShown(method, compiled))
            .Select(method => (method.Key, symbols.Format(method)))
            .ToImmutableArray();
        var shownConstructed = constructedMethods
            .Select(method => (Method: method, Definition: methods.GetMethod(method.DefinitionKey)))
            .Where(shown => _shown.IsShown(shown.Definition, compiled))
            .Select(shown => new NamedConstructedMethod(shown.Method.Instance, shown.Method.DefinitionKey, symbols.Format(shown.Definition)))
            .ToImmutableArray();
        var table = _tables.Create(running).Build(shownMethods, shownConstructed, sourceLocations);
        var traceOffset = exceptionFields.Resolve("_stackTrace") ??
            throw new InvalidOperationException(
                "stack traces require the reachable System.Exception._stackTrace field");
        return new(table.DirectMethodIds, table.ConstructedMethodIds, table.Symbols, table.LocationSymbols,
            traceOffset, typeLayouts.StringTypeId.Value)
        {
            ConstructedDefinitions = shownConstructed.ToImmutableDictionary(
                method => method.Instance, method => method.DefinitionKey, StringComparer.Ordinal),
            Numbers = table.Numbers,
        };
    }
}

/// <summary>
/// A stack-trace plan's numbering: each shown method in order, then one symbol for each
/// source line its locations name, method by method. The plan builder and the early
/// cutoff, which renumbers the last compile's methods against the current sources, use it
/// alike.
/// </summary>
internal sealed record StackTraceSymbolTable(
    ImmutableDictionary<EntityKey, int> DirectMethodIds,
    ImmutableDictionary<string, int> ConstructedMethodIds,
    ImmutableArray<WasmStackTraceSymbol> Symbols,
    ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>> LocationSymbols)
{
    // The numbers of a program that takes the place of a running one, which has symbols of methods it no longer has.
    public StackTraceNumbers? Numbers { get; init; }

    // What a frame at the location is called, or null for one that names no line: its frame is called by the method.
    public static string? LocationName(string method, WasmSourceLocation location) =>
        location.Document is null || location.StartLine <= 0 ? null : $"{method} in {location.Document}:line {location.StartLine}";

    // Everything of a table the code reads: its symbols' numbers, each method's name and, per
    // method, which symbols its locations take. A location's name (its document and line) is
    // left out: only the method-symbols sidecar and the build ID read it, so two tables alike
    // here differ in their methods' code only by the IL offsets of their locations, which each
    // method's own code alone reads, and otherwise in the sidecar and build ID a compile
    // derives from the names.
    public static Units.UnitFingerprint Fingerprint(
        ImmutableArray<WasmStackTraceSymbol> symbols,
        IReadOnlyDictionary<int, ImmutableArray<StackTraceLocationSymbol>> locations)
    {
        ArgumentNullException.ThrowIfNull(locations);
        var named = locations.Values.SelectMany(static list => list).Select(static location => location.SymbolId)
            .Except(locations.Keys).ToHashSet();
        var fingerprint = new Units.UnitFingerprintBuilder();
        fingerprint.Add(symbols.Length);
        foreach (var symbol in symbols)
        {
            fingerprint.Add(symbol.Id);
            if (!named.Contains(symbol.Id)) fingerprint.Add(symbol.Name);
        }
        fingerprint.Add(locations.Count);
        foreach (var (method, list) in locations.OrderBy(pair => pair.Key))
        {
            fingerprint.Add(method);
            fingerprint.Add(list.Length);
            foreach (var location in list) fingerprint.Add(location.SymbolId);
        }
        return fingerprint.Finish();
    }

    public static StackTraceSymbolTable Build(
        IReadOnlyList<(EntityKey Method, string Name)> directMethods,
        IReadOnlyList<NamedConstructedMethod> constructedMethods,
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sourceLocations)
    {
        ArgumentNullException.ThrowIfNull(directMethods);
        ArgumentNullException.ThrowIfNull(constructedMethods);
        ArgumentNullException.ThrowIfNull(sourceLocations);
        var direct = ImmutableDictionary.CreateBuilder<EntityKey, int>();
        var constructed = ImmutableDictionary.CreateBuilder<string, int>(StringComparer.Ordinal);
        var methodSymbols = ImmutableArray.CreateBuilder<WasmStackTraceSymbol>();
        var id = 1;
        foreach (var (method, name) in directMethods)
        {
            direct.Add(method, id);
            methodSymbols.Add(new(id++, name));
        }
        foreach (var method in constructedMethods)
        {
            constructed.Add(method.Instance, id);
            methodSymbols.Add(new(id++, method.Name));
        }
        var locationIds = ImmutableDictionary.CreateBuilder<int, ImmutableArray<StackTraceLocationSymbol>>();
        foreach (var (method, name) in directMethods)
        {
            AddLocations(method, direct[method], name);
        }
        foreach (var method in constructedMethods)
        {
            AddLocations(method.DefinitionKey, constructed[method.Instance], method.Name);
        }
        return new(direct.ToImmutable(), constructed.ToImmutable(), methodSymbols.ToImmutable(), locationIds.ToImmutable());

        void AddLocations(EntityKey definition, int methodId, string methodName)
        {
            if (!sourceLocations.TryGetValue(definition, out var locations))
            {
                return;
            }
            var byOffset = ImmutableArray.CreateBuilder<StackTraceLocationSymbol>();
            foreach (var location in locations.OrderBy(location => location.Offset))
            {
                if (LocationName(methodName, location) is not { } name)
                {
                    byOffset.Add(new(location.Offset, methodId));
                    continue;
                }
                var symbolId = id++;
                byOffset.Add(new(location.Offset, symbolId));
                methodSymbols.Add(new(symbolId, name));
            }
            if (byOffset.Count != 0)
            {
                locationIds.Add(methodId, byOffset.ToImmutable());
            }
        }
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// A constructed method, by its instance's canonical name.
internal readonly record struct StackTraceConstructedMethod(
    string Instance,
    EntityKey DefinitionKey);

// The name is what a stack trace calls it: its definition's, which its other instances share.
internal readonly record struct NamedConstructedMethod(
    string Instance,
    EntityKey DefinitionKey,
    string Name);

internal sealed record StackTraceMethodPlan(
    IReadOnlyDictionary<EntityKey, int> DirectMethodIds,
    IReadOnlyDictionary<string, int> ConstructedMethodIds,
    ImmutableArray<WasmStackTraceSymbol> Symbols,
    IReadOnlyDictionary<int, ImmutableArray<StackTraceLocationSymbol>> LocationSymbols,
    int ExceptionTraceOffset,
    int StringTypeId)
{
    // Each shown constructed method's definition, whose source locations it takes.
    public IReadOnlyDictionary<string, EntityKey> ConstructedDefinitions { get; init; } =
        ImmutableDictionary<string, EntityKey>.Empty;

    // The numbers of a program that takes the place of a running one, which has symbols of methods it no longer has.
    public StackTraceNumbers? Numbers { get; init; }

    public static StackTraceMethodPlan Disabled { get; } = new(
        ImmutableDictionary<EntityKey, int>.Empty,
        ImmutableDictionary<string, int>.Empty,
        [],
        ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty,
        0,
        0);
}

/// <summary>
/// The stack-trace numbering a method's emission looks up: its id, and the symbol each
/// instruction's source location resolves to.
/// </summary>
internal sealed record StackTraceMethodLookups(
    IEntryLookup<EntityKey, int> DirectMethodIds,
    IEntryLookup<string, int> ConstructedMethodIds,
    IEntryLookup<TracedMethod, ImmutableArray<StackTraceLocationSymbol>> LocationSymbols)
{
    public static StackTraceMethodLookups None { get; } = Of(StackTraceMethodPlan.Disabled);

    public static StackTraceMethodLookups Of(StackTraceMethodPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return new(Lookups.Of(plan.DirectMethodIds), Lookups.Of(plan.ConstructedMethodIds), new LocationSymbolLookup(plan.LocationSymbols));
    }

    public ProgramNumber ResolveSymbolId(TracedMethod method, int instructionOffset)
    {
        if (!LocationSymbols.TryGetValue(method, out var locations) ||
            locations.IsEmpty)
        {
            return method.Number;
        }

        var lower = 0;
        var upper = locations.Length - 1;
        var resolved = method.Number;
        while (lower <= upper)
        {
            var middle = lower + ((upper - lower) / 2);
            var candidate = locations[middle];
            if (candidate.Offset > instructionOffset)
            {
                upper = middle - 1;
            }
            else
            {
                resolved = new(ProgramNumberKind.TracedLocation, candidate.SymbolId);
                lower = middle + 1;
            }
        }
        return resolved;
    }
}

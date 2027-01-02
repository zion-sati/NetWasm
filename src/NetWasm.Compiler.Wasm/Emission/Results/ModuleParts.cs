// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Wasm.Emission.Results;

/// <summary>
/// What a hot-reload build's module is made of: the index of each function by its name, which it has in every compile that has
/// the function; the static data with the places the emission gave its own; and the first address free after it.
/// </summary>
internal sealed record ModuleParts(
    ImmutableDictionary<string, int> Functions,
    ImmutableArray<DataSegment> Data,
    ImmutableArray<KeyValuePair<StaticDataKey, StaticDataPlacement>> Placements,
    int NextAddress)
{
    // The functions that ready a program as it starts, which a program that runs is past.
    public ImmutableHashSet<int> StartFunctions { get; init; } = [];

    // The functions that say how a program starts: its entry, in the form of its Main, and the one that runs its module
    // initializers. What an edit adds to one should have run before the program did.
    public ImmutableHashSet<int> EntryFunctions { get; init; } = [];

    // The functions the runtime calls for an exception filter or a finalizer. Each has a case for every one the program has.
    public ImmutableHashSet<int> RuntimeDispatchers { get; init; } = [];

    // The function that registers the Type objects edits add, as a program starts.
    public ImmutableHashSet<int> AddedTypeObjectFunctions { get; init; } = [];

    // The numbers of the exception filters, by the names a later compile finds them by.
    public ImmutableDictionary<string, int> Filters { get; init; } = ImmutableDictionary<string, int>.Empty;

    // The stack-trace symbols, where the module has stack traces.
    public StackTraceNumbers? StackTraces { get; init; }
}

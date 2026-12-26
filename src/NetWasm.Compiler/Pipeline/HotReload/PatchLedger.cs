// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// What the edits since a hot-reload build's last full compile added to it, and the static data left for more: the next
/// free address and the end of the room (PatchReserve), what a string object's header holds, and the function indices free
/// for more, whose slots the running program's table has. An edit reads what earlier ones added, since the running program
/// keeps it.
/// </summary>
internal sealed record PatchLedger(int NextAddress, int EndAddress, int StringTypeId, int NextFunction, int EndFunction)
{
    public ImmutableArray<AppendedString> Strings { get; init; } = [];

    // The catch clause tables of the exception groups edits added.
    public ImmutableArray<AppendedClauseTable> ClauseTables { get; init; } = [];

    // The functions edits added, in index order.
    public ImmutableArray<AppendedFunction> Functions { get; init; } = [];

    // The shared dispatch functions edits added, each in the same range.
    public ImmutableArray<AppendedDispatch> Dispatches { get; init; } = [];

    // The stack-trace symbols of the methods edits wrote; none before the first edit of a build with stack traces.
    public PatchSymbolLedger? Symbols { get; init; }
}

/// <summary>A literal an edit added, as UTF-16 code units: one may be half of a surrogate pair, which JSON does not hold.</summary>
internal sealed record AppendedString(ImmutableArray<ushort> CodeUnits, int Address);

/// <summary>What the clauses of an exception group an edit added catch, in order, and where the table of their type IDs is.</summary>
internal sealed record AppendedClauseTable(ImmutableArray<int> TypeIds, int Address);

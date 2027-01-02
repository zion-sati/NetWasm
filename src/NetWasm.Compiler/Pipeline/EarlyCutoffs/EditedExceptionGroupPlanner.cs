// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedExceptionGroupPlanner(
    IUnitExceptionGroupDescriber descriptions,
    IStructuredExceptionGroupKeyFactory keys,
    IExceptionClauseTableEncoder tables) : IEditedExceptionGroupPlanner
{
    private readonly IUnitExceptionGroupDescriber _descriptions = descriptions ?? throw new ArgumentNullException(nameof(descriptions));
    private readonly IStructuredExceptionGroupKeyFactory _keys = keys ?? throw new ArgumentNullException(nameof(keys));
    private readonly IExceptionClauseTableEncoder _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    public CutoffFinding<EditedExceptionGroups> Plan(WrittenMethods written, WasmMethodLoweringResult lowering, UnitStore store,
        ITypeLayoutProvider types, IReadOnlyDictionary<ExceptionClauseKey, int> filters, PatchLedger? ledger)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(lowering);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(filters);
        var groups = ImmutableArray.CreateBuilder<KeyValuePair<StructuredExceptionGroupKey, ExceptionGroupMetadata>>();
        var segments = ImmutableArray.CreateBuilder<DataSegment>();
        foreach (var method in written.Analyzed.Methods)
        {
            var name = method.Method.CanonicalName;
            var lowered = lowering.Of(method.Method);
            // A group with a filter has no description to compare, and its filter is one of the edit. A method that had one has no unit.
            if (!written.Appended.ContainsKey(name) && _descriptions.Describe(lowered, method.Body.Body.ExceptionRegions) is { } described &&
                store.Find(name) is { } unit)
            {
                var record = store.Segments[unit.Segment]!.Record(unit.Offset);
                if (record.HasExceptionGroups && UnitExceptionGroups.Same(record.ExceptionGroups(), described)) continue;
            }
            if (ledger is null) return Blocked($"{name} changed its exception groups");
            foreach (var (id, group) in lowered.ExceptionGroups)
            {
                var clauses = _tables.Encode(lowered, group, filters, types);
                // The code of a group that only cleans up reads no table.
                if (clauses.Numbers.IsEmpty)
                {
                    groups.Add(new(_keys.Create(lowered, id), default));
                    continue;
                }
                if (Table(ledger, clauses.Numbers) is not { } table)
                {
                    // Tables hold 32-bit numbers.
                    table = new(clauses.Numbers, ManagedTypeLayoutCompiler.Align(ledger.NextAddress, sizeof(int)));
                    var end = table.Address + clauses.Numbers.Length * sizeof(int);
                    if (end > ledger.EndAddress) return Blocked("the room for the static data of edits is full");
                    segments.Add(new(table.Address, Bytes(clauses.Numbers)));
                    ledger = ledger with { NextAddress = end, ClauseTables = ledger.ClauseTables.Add(table) };
                }
                groups.Add(new(_keys.Create(lowered, id), new ExceptionGroupMetadata(table.Address, clauses.ClauseCount, clauses.HasFilters)));
            }
        }
        return new EditedExceptionGroups(groups.ToImmutable(), segments.ToImmutable(), ledger);
    }

    // A table an earlier edit added, or an earlier group of this one, with the same clauses. How many they are is the reader's to know.
    private static AppendedClauseTable? Table(PatchLedger ledger, ImmutableArray<int> clauses) =>
        ledger.ClauseTables.FirstOrDefault(table => table.Numbers.SequenceEqual(clauses));

    private static ImmutableArray<byte> Bytes(ImmutableArray<int> numbers)
    {
        var bytes = new byte[numbers.Length * sizeof(int)];
        for (var index = 0; index < numbers.Length; index++)
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * sizeof(int)), numbers[index]);
        return [.. bytes];
    }

    private static CutoffFinding<EditedExceptionGroups> Blocked(string obstacle) => CutoffFinding<EditedExceptionGroups>.Blocked(obstacle);
}

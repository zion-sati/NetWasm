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
    IStructuredExceptionGroupKeyFactory keys) : IEditedExceptionGroupPlanner
{
    private readonly IUnitExceptionGroupDescriber _descriptions = descriptions ?? throw new ArgumentNullException(nameof(descriptions));
    private readonly IStructuredExceptionGroupKeyFactory _keys = keys ?? throw new ArgumentNullException(nameof(keys));

    public CutoffFinding<EditedExceptionGroups> Plan(WrittenMethods written, WasmMethodLoweringResult lowering, UnitStore store,
        ITypeLayoutProvider types, PatchLedger? ledger)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(lowering);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(types);
        var groups = ImmutableArray.CreateBuilder<KeyValuePair<StructuredExceptionGroupKey, ExceptionGroupMetadata>>();
        var segments = ImmutableArray.CreateBuilder<DataSegment>();
        foreach (var method in written.Analyzed.Methods)
        {
            var name = method.Method.CanonicalName;
            var lowered = lowering.Of(method.Method);
            if (_descriptions.Describe(lowered, method.Body.Body.ExceptionRegions) is not { } described)
                return Blocked($"{name} has an exception filter");
            if (!written.Appended.ContainsKey(name))
            {
                if (store.Find(name) is not { } unit) return Blocked($"{name} has no unit to compare its exception groups with");
                var record = store.Segments[unit.Segment]!.Record(unit.Offset);
                if (record.HasExceptionGroups && UnitExceptionGroups.Same(record.ExceptionGroups(), described)) continue;
            }
            if (ledger is null) return Blocked($"{name} changed its exception groups");
            foreach (var (id, group) in lowered.ExceptionGroups)
            {
                ImmutableArray<int> caught = [.. group.Clauses.Where(static clause => clause.Kind == CilExceptionRegionKind.Catch)
                    .Select(clause => (clause.CatchTypeIdentity is { } identity
                        ? types.GetObjectLayout(identity)
                        : types.GetObjectLayout(clause.CatchType!.Value)).TypeId.Value)];
                // The code of a group that only cleans up reads no table.
                if (caught.IsEmpty)
                {
                    groups.Add(new(_keys.Create(lowered, id), default));
                    continue;
                }
                if (Table(ledger, caught) is not { } table)
                {
                    // Tables hold 32-bit type IDs.
                    table = new(caught, ManagedTypeLayoutCompiler.Align(ledger.NextAddress, sizeof(int)));
                    var end = table.Address + caught.Length * sizeof(int);
                    if (end > ledger.EndAddress) return Blocked("the room for the static data of edits is full");
                    segments.Add(new(table.Address, Bytes(caught)));
                    ledger = ledger with { NextAddress = end, ClauseTables = ledger.ClauseTables.Add(table) };
                }
                groups.Add(new(_keys.Create(lowered, id), new ExceptionGroupMetadata(table.Address, caught.Length, hasFilters: false)));
            }
        }
        return new EditedExceptionGroups(groups.ToImmutable(), segments.ToImmutable(), ledger);
    }

    // A table an earlier edit added, or an earlier group of this one, whose clauses catch the same.
    private static AppendedClauseTable? Table(PatchLedger ledger, ImmutableArray<int> caught) =>
        ledger.ClauseTables.FirstOrDefault(table => table.TypeIds.SequenceEqual(caught));

    private static ImmutableArray<byte> Bytes(ImmutableArray<int> typeIds)
    {
        var bytes = new byte[typeIds.Length * sizeof(int)];
        for (var index = 0; index < typeIds.Length; index++)
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * sizeof(int)), typeIds[index]);
        return [.. bytes];
    }

    private static CutoffFinding<EditedExceptionGroups> Blocked(string obstacle) => CutoffFinding<EditedExceptionGroups>.Blocked(obstacle);
}

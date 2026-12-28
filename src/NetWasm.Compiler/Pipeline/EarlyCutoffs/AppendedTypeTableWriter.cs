// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Reads the table out of the running program's module and writes it where it is, in the room its place has.</summary>
internal sealed class AppendedTypeTableWriter(
    IRuntimeTypeTableFactReader facts,
    IAddedTypeEntryReader entries,
    IStaticImageReader images,
    IRuntimeTypeTableExtender tables,
    IDataDifferenceFinder differences) : IAppendedTypeTableWriter
{
    private readonly IRuntimeTypeTableFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IAddedTypeEntryReader _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStaticImageReader _images = images ?? throw new ArgumentNullException(nameof(images));
    private readonly IRuntimeTypeTableExtender _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly IDataDifferenceFinder _differences = differences ?? throw new ArgumentNullException(nameof(differences));

    public CutoffFinding<DataSegment[]> Write(ImmutableArray<AddedType> types, KeptCompilation kept,
        IReadOnlySet<InputFingerprint> items, WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(items);
        var (numbers, facts) = (kept.Plans.Numbers, _facts.Read(items));
        var added = ImmutableArray.CreateBuilder<RuntimeTypeTableEntry>(types.Length);
        foreach (var type in types)
        {
            if (!_entries.Read(type, facts, numbers).Holds(out var entry, out var untold)) return Blocked(untold);
            added.Add(entry);
        }
        var place = numbers.StaticData[new(StaticDataKind.TypeTable, "")];
        var image = _images.Read(kept.Compile.Module, kept.Facts.PatchLedger!.EndAddress);
        var form = new RuntimeTypeTableForm(WasmTargetLayout.For(target).ObjectReferenceSize, RuntimeTypeTableForm.EditedSectionMultiple,
            facts.Attributes, facts.Interfaces);
        if (_tables.Extend(image.AsSpan(place.Address, place.Size), form, added.MoveToImmutable()) is not { } table)
            return Blocked("the type table has no room for the types the edit adds");
        return _differences.Find(new(place.Address, table), image).ToArray();
    }

    private static CutoffFinding<DataSegment[]> Blocked(string obstacle) => CutoffFinding<DataSegment[]>.Blocked(obstacle);
}

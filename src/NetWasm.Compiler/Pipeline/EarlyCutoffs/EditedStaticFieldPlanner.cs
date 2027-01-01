// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// Gives the static fields an edit is the first to name their storage in the room for edits, whose bytes are zero, and each
/// reference in them an entry in the table the collector reads, whose spare ones the running program counts already. A field of
/// constants gets the bytes that the assembly has for it. Its type is one that the C# compiler made up for the size, and of which
/// there are no objects. The room only grows, so the table stays in the order of the addresses. A field the running program had before an edit took
/// it away is where it was.
/// </summary>
internal sealed class EditedStaticFieldPlanner(IAppendableStaticFieldReader fields) : IEditedStaticFieldPlanner
{
    // A span of constants may be of any number.
    private const int LargestAlignment = sizeof(long);

    private readonly IAppendableStaticFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CutoffFinding<EditedStaticFields> Plan(EditedMethods analyzed, PatchLedger ledger, UnitPlans plans, UnitAnswers last, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(metadata);
        var missing = analyzed.Methods.SelectMany(method => _fields.Read(method, metadata)).DistinctBy(Asked)
            .Where(field => !last.Holds(Asked(field).Kind, Asked(field).Key))
            .OrderBy(static field => field.Definition.Key.Assembly.Name, StringComparer.Ordinal).ThenBy(static field => field.Definition.Key.MetadataToken)
            .ThenBy(static field => field.CanonicalName, StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<(UnitQueryKind, string), StaticFieldLayout>();
        var constantTypes = ImmutableDictionary.CreateBuilder<string, ValueLayout>();
        var entries = ImmutableArray.CreateBuilder<DataSegment>();
        foreach (var field in missing)
        {
            var (key, constructed) = (field.Definition.Key, field.IsConstructed ? field.CanonicalName : null);
            var (type, constants) = (field.FieldType.CanonicalName, field.Definition.InitialData);
            var isLaidOut = last.Holds(UnitQueryKind.ValueLayout, type);
            if (!constants.IsDefaultOrEmpty && !isLaidOut) constantTypes[type] = new(field.FieldType, constants.Length, 1, []);
            var place = constructed is null ? new StaticDataKey(StaticDataKind.StaticField, key.ToString()) : new(StaticDataKind.ConstructedStaticField, constructed);
            if (plans.Numbers.StaticData.TryGetValue(place, out var had))
            {
                layouts.Add(Asked(field), new(had.Address));
                continue;
            }
            if (ledger.StaticFields.FirstOrDefault(added => added.Field == key && added.Constructed == constructed) is not { } placed)
            {
                if (constants.IsDefaultOrEmpty && !isLaidOut) return Blocked($"{field.Definition.Name} is of {type}, which the program does not have");
                var storage = constants.IsDefaultOrEmpty ? last.Get<ValueLayout>(UnitQueryKind.ValueLayout, type) : new(field.FieldType, constants.Length, LargestAlignment, []);
                var address = ManagedTypeLayoutCompiler.Align(ledger.NextAddress, storage.Alignment);
                if (storage.Size > ledger.EndAddress - address) return Blocked("the room for the static data of edits is full");
                placed = new(key, constructed, address, storage.Size, [.. storage.ReferenceOffsets.Select(offset => address + offset)]);
                var count = plans.Numbers.StaticRoots.Length + ledger.StaticFields.Sum(static added => added.Roots.Length);
                if (placed.Roots.Length > plans.Numbers.StaticRootCapacity!.Value - count) return Blocked("the room for the static fields of edits is full");
                var table = plans.Numbers.StaticData[new(StaticDataKind.StaticRootTable, "")].Address;
                // The table starts with its count.
                entries.AddRange(placed.Roots.Select((root, index) => new DataSegment(table + (1 + count + index) * sizeof(int), Entry(root))));
                if (!constants.IsDefaultOrEmpty) entries.Add(new(address, constants));
                ledger = ledger with { NextAddress = address + storage.Size, StaticFields = ledger.StaticFields.Add(placed) };
            }
            layouts.Add(Asked(field), new(placed.Address));
        }
        return new EditedStaticFields(layouts.ToImmutable(), entries.ToImmutable(), ledger) { ConstantTypes = constantTypes.ToImmutable() };
    }

    private static (UnitQueryKind Kind, string Key) Asked(FieldInstanceModel field) => field.IsConstructed
        ? (UnitQueryKind.StaticField, field.CanonicalName)
        : (UnitQueryKind.StaticFieldOfDefinition, UnitQueryKeys.Of(field.Definition.Key));

    private static ImmutableArray<byte> Entry(int root)
    {
        var bytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, root);
        return [.. bytes];
    }

    private static CutoffFinding<EditedStaticFields> Blocked(string obstacle) => CutoffFinding<EditedStaticFields>.Blocked(obstacle);
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.Values;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The words of a method's value frame that hold references, one bit a
// reference-sized word, and the locals and arguments whose frame storage they
// cover. A collection traces those words as they are when it runs, so it sees
// what a callee stores through a byref, a span or a ref field into them, and a
// safepoint need not publish them.
internal sealed record ValueFrameReferenceMap(
    ImmutableArray<ulong> Words,
    ImmutableHashSet<(bool IsArgument, int Index)> Storages)
{
    public static ValueFrameReferenceMap Empty { get; } = new([], []);

    // The byte ranges of mapped words that nothing writes before the first
    // safepoint, so the frame's entry zeroes them.
    public ImmutableArray<(int Offset, int Size)> EntryClears { get; init; } = [];

    // The locals an aggregate plan splits, with the offsets of the fields it keeps in lanes. The other fields' current
    // values are always in the frame, where the map covers them.
    public ImmutableDictionary<int, ImmutableHashSet<int>> LaneOffsets { get; init; } = [];

    public bool CoversNothing => Storages.IsEmpty && LaneOffsets.IsEmpty;

    // Whether the map covers every filter capture that holds a reference, so a collection reads
    // them all where they live and no filter root frame needs copies.
    public bool CoversCaptures(FilterEnvironmentLayout filters)
    {
        ArgumentNullException.ThrowIfNull(filters);
        return filters.Captures.Values.All(capture =>
            capture.Roots.IsEmpty || Storages.Contains((capture.Slot.IsArgument, capture.Slot.Index)));
    }

    // What the map covers at every safepoint of a method that enters its frame on one side of an if: the locals that only
    // that side uses. The other side reads an argument from its parameter and a scalar from its Wasm local, so those keep
    // their publication.
    public ValueFrameReferenceMap OnOneSide(ImmutableHashSet<int> scalars)
    {
        ArgumentNullException.ThrowIfNull(scalars);
        return this with { Storages = [.. Storages.Where(storage => !storage.IsArgument && !scalars.Contains(storage.Index))] };
    }

    // A local's or an argument's own storage, as against what a byref it holds
    // addresses.
    public bool Covers(RootSource source) => source.Kind switch
    {
        RootSourceKind.Local => Storages.Contains((false, source.Index)) ||
            LaneOffsets.TryGetValue(source.Index, out var lanes) && !lanes.Contains(source.ByteOffset),
        RootSourceKind.Argument => Storages.Contains((true, source.Index)),
        _ => false,
    };
}

internal interface IValueFrameReferenceMapPlanner
{
    ValueFrameReferenceMap Plan(
        StructuredMethodHeader header,
        ValueFrameLayout layout,
        FilterEnvironmentLayout filters,
        ManagedAggregateSsaPlan? aggregates);
}

// Maps every frame storage a byref can address, since a callee publishes only
// the byref, not what it addresses: locals, arguments, filter captures, the
// temporaries newobj constructs value types in and the nullables a member
// execution's methods return. A slot a filter captures lives
// in its capture, which every load and store of it uses, so the map covers it
// there and no safepoint publishes it. The fields of an aggregate that its plan
// keeps in lane locals keep their own publication as well, since their current
// values can be in the lanes; their frame words hold their own type or zero, so
// a stale word keeps an object alive no longer than the frame, as an untracked
// local does on CoreCLR. A local promoted to a Wasm local holds no references.
internal sealed class ValueFrameReferenceMapPlanner(
    ITargetLayout layouts,
    IValueLayoutProvider values,
    IArgumentSignatureTypeResolver argumentTypes) : IValueFrameReferenceMapPlanner
{
    public ValueFrameReferenceMap Plan(
        StructuredMethodHeader header,
        ValueFrameLayout layout,
        FilterEnvironmentLayout filters,
        ManagedAggregateSsaPlan? aggregates)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(filters);
        var size = layouts.Target.ObjectReferenceSize;
        var bits = new SortedSet<int>();
        var cleared = new SortedSet<int>();
        var storages = ImmutableHashSet.CreateBuilder<(bool IsArgument, int Index)>();
        var laneOffsets = ImmutableDictionary.CreateBuilder<int, ImmutableHashSet<int>>();
        foreach (var (index, offset) in layout.LocalOffsets)
        {
            if (!layout.AddressTakenScalarPromotions.PromotedLocals.ContainsKey(index))
                AddStorage(false, index, offset, header.LocalSignatureTypes[index]);
        }
        foreach (var (index, offset) in layout.ArgumentOffsets)
            AddStorage(true, index, offset, argumentTypes.Resolve(header, index));
        // A captured slot is its local's or argument's storage from the frame's
        // entry, which zeroes or copies it.
        foreach (var capture in filters.Captures.Values)
        {
            if (Add(capture.Offset, capture.Type, clear: false) && !IsAggregate(capture.Slot.IsArgument, capture.Slot.Index))
                storages.Add((capture.Slot.IsArgument, capture.Slot.Index));
        }
        // newobj zeroes its temporary only when it runs, after earlier safepoints.
        foreach (var (instruction, type) in layout.ConstructedValueTypes)
            Add(layout.TemporaryOffsets[instruction], type, clear: true);
        foreach (var (type, offset) in layout.MemberResultOffsets) Add(offset, type, clear: true);
        if (bits.Count == 0) return ValueFrameReferenceMap.Empty;
        var words = new ulong[bits.Max / 64 + 1];
        foreach (var bit in bits) words[bit / 64] |= 1UL << (bit % 64);
        return new([.. words], storages.ToImmutable()) { EntryClears = Runs(cleared, size), LaneOffsets = laneOffsets.ToImmutable() };

        void AddStorage(bool isArgument, int index, int offset, CliTypeIdentity type)
        {
            var aggregate = IsAggregate(isArgument, index);
            // An aggregate argument split into lanes is read from the caller's
            // copy; its own storage is written first at a materialization. A
            // captured argument lives in its capture, which the map covers.
            if (!Add(offset, type, clear: aggregate && isArgument) || (aggregate || isArgument) && filters.Captures.ContainsKey(new(isArgument, index)))
                return;
            if (!aggregate)
                storages.Add((isArgument, index));
            else if (!isArgument)
            {
                laneOffsets.Add(index, [.. aggregates!.Lanes
                    .Where(lane => lane.Storage == new ManagedAggregateStorageId(ManagedAggregateStorageKind.Local, index))
                    .Select(static lane => lane.ByteOffset)]);
            }
        }

        bool IsAggregate(bool isArgument, int index) => aggregates?.Storages.ContainsKey(new(
            isArgument ? ManagedAggregateStorageKind.Argument : ManagedAggregateStorageKind.Local, index)) == true;

        bool Add(int offset, CliTypeIdentity type, bool clear)
        {
            var lanes = Lanes(type);
            foreach (var lane in lanes)
            {
                if ((offset + lane) % size != 0)
                {
                    throw new CompilerException(new(DiagnosticCode.CompilerInvariant,
                        $"A reference in the value frame at offset {offset + lane} is not aligned to {size} bytes.",
                        header.Method.Name));
                }
                bits.Add((offset + lane) / size);
                if (clear) cleared.Add((offset + lane) / size);
            }
            return !lanes.IsEmpty;
        }
    }

    // Consecutive words as byte ranges.
    private static ImmutableArray<(int Offset, int Size)> Runs(SortedSet<int> words, int size)
    {
        var runs = ImmutableArray.CreateBuilder<(int Offset, int Size)>();
        foreach (var word in words)
        {
            if (runs.Count != 0 && runs[^1].Offset + runs[^1].Size == word * size)
                runs[^1] = (runs[^1].Offset, runs[^1].Size + size);
            else
                runs.Add((word * size, size));
        }
        return runs.ToImmutable();
    }

    private ImmutableArray<int> Lanes(CliTypeIdentity type)
    {
        type = type.Unmodified();
        return type.StackKind switch
        {
            CliValueKind.ManagedReference or CliValueKind.ManagedAddress => [0],
            CliValueKind.ValueType => values.GetValueLayout(type).ReferenceOffsets,
            _ => [],
        };
    }
}

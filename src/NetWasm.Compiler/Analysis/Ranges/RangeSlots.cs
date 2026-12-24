// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;

namespace NetWasm.Compiler.Analysis.Ranges;

// The range each of a method's slots holds at one point, null where it has none. The states at a method's blocks differ in
// the few slots a block changes. So the slots are a tree that never changes: a few ranges, or parts that are slots
// themselves. A state with a change shares every other part, which is then neither copied, compared nor joined.
[CollectionBuilder(typeof(RangeSlots), nameof(Create))]
internal sealed class RangeSlots : IReadOnlyList<IntegerRange?>
{
    private const int Width = 8;

    private readonly ImmutableArray<IntegerRange?> _ranges;
    private readonly ImmutableArray<RangeSlots> _parts;

    // How many slots each part holds, the last one perhaps fewer; 0 where the ranges are held here.
    private readonly int _partSize;
    private Int128[]? _ends;

    private RangeSlots(ImmutableArray<IntegerRange?> ranges)
    {
        _ranges = ranges;
        _parts = [];
        Count = ranges.Length;
    }

    private RangeSlots(ImmutableArray<RangeSlots> parts, int partSize)
    {
        _ranges = [];
        _parts = parts;
        _partSize = partSize;
        Count = partSize * (parts.Length - 1) + parts[^1].Count;
    }

    public int Count { get; }

    // Every bound a slot's range has, once. Kept, since states share their parts: only a part with a change is read again.
    public IReadOnlyList<Int128> Ends => _ends ??= _partSize == 0
        ? [.. _ranges.OfType<IntegerRange>().SelectMany(static range => new[] { range.Low, range.High }).Distinct()]
        : [.. _parts.SelectMany(static part => part.Ends).Distinct()];

    public IntegerRange? this[int slot] => _partSize == 0 ? _ranges[slot] : _parts[slot / _partSize][slot % _partSize];

    public static RangeSlots Create(ReadOnlySpan<IntegerRange?> ranges)
    {
        if (ranges.Length <= Width) return new([.. ranges]);
        var partSize = Width;
        while (partSize * Width < ranges.Length) partSize *= Width;
        var parts = ImmutableArray.CreateBuilder<RangeSlots>();
        for (var first = 0; first < ranges.Length; first += partSize)
        {
            parts.Add(Create(ranges.Slice(first, Math.Min(partSize, ranges.Length - first))));
        }
        return new(parts.ToImmutable(), partSize);
    }

    public RangeSlots With(int slot, IntegerRange? range)
    {
        if (_partSize == 0) return _ranges[slot] == range ? this : new(_ranges.SetItem(slot, range));
        var part = _parts[slot / _partSize];
        var changed = part.With(slot % _partSize, range);
        return ReferenceEquals(changed, part) ? this : new(_parts.SetItem(slot / _partSize, changed), _partSize);
    }

    // Joins the slots whose ranges differ, given the slot, its range here and its range there; a slot that holds the same
    // in both keeps it.
    public RangeSlots Join(RangeSlots other, Func<int, IntegerRange?, IntegerRange?, IntegerRange?> joined)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(joined);
        ArgumentOutOfRangeException.ThrowIfNotEqual(other.Count, Count);
        if (ReferenceEquals(this, other)) return this;
        var slots = this;
        for (var slot = 0; slot < _ranges.Length; slot++)
        {
            if (_ranges[slot] != other._ranges[slot]) slots = slots.With(slot, joined(slot, _ranges[slot], other._ranges[slot]));
        }
        for (var index = 0; index < _parts.Length; index++)
        {
            var first = index * _partSize;
            var part = _parts[index].Join(other._parts[index], (slot, here, there) => joined(first + slot, here, there));
            if (!ReferenceEquals(part, _parts[index])) slots = new(slots._parts.SetItem(index, part), _partSize);
        }
        return slots;
    }

    public bool SameAs(RangeSlots other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ReferenceEquals(this, other) || Count == other.Count && _ranges.SequenceEqual(other._ranges) &&
            _parts.Zip(other._parts).All(static pair => pair.First.SameAs(pair.Second));
    }

    public IEnumerator<IntegerRange?> GetEnumerator() => _ranges.Concat(_parts.SelectMany(static part => part)).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

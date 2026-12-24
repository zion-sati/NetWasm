// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The units of the last compile: the manifest's index over its live segments. Disposing it
/// releases every segment's memory.
/// </summary>
internal sealed class UnitStore : IDisposable
{
    private readonly byte[] _manifest;
    private readonly int _slots;
    private readonly int _index;
    private readonly UnitSegment?[] _segments;
    private readonly int[] _unitsAtWrite;

    // The manifest's index is at the given offset, as UnitStoreReader checked it.
    internal UnitStore(byte[] manifest, int slots, int index, UnitSegment?[] segments, int[] unitsAtWrite,
        int count, int nextSequence)
    {
        _manifest = manifest;
        _slots = slots;
        _index = index;
        _segments = segments;
        _unitsAtWrite = unitsAtWrite;
        Count = count;
        NextSequence = nextSequence;
    }

    internal static UnitStore Empty => new([], 0, 0, [], [], 0, 1);

    internal int Count { get; }
    internal int NextSequence { get; }
    internal IReadOnlyList<UnitSegment?> Segments => _segments;

    // How many units a segment held when it was written.
    internal int UnitsAtWrite(int segment) => _unitsAtWrite[segment];

    // Every unit the manifest lists: the units the last compile used.
    internal IEnumerable<UnitLocation> LiveUnits()
    {
        for (var slot = 0; slot < _slots; slot++)
        {
            var entry = _manifest.AsSpan(_index + slot * UnitStoreFormat.SlotSize, UnitStoreFormat.SlotSize);
            var ordinal = BinaryPrimitives.ReadUInt16LittleEndian(entry[8..]);
            if (ordinal == UnitStoreFormat.EmptySlot || ordinal >= _segments.Length || _segments[ordinal] is null)
                continue;
            yield return new(ordinal, (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]));
        }
    }

    internal UnitLocation? Find(ReadOnlySpan<char> identity)
    {
        if (_slots == 0)
            return null;
        var hash = UnitStoreFormat.HashOf(identity);
        var mask = _slots - 1;
        var slot = (int)(hash & (ulong)mask);
        for (var probe = 0; probe < _slots; probe++, slot = (slot + 1) & mask)
        {
            var entry = _manifest.AsSpan(_index + slot * UnitStoreFormat.SlotSize, UnitStoreFormat.SlotSize);
            var ordinal = BinaryPrimitives.ReadUInt16LittleEndian(entry[8..]);
            if (ordinal == UnitStoreFormat.EmptySlot)
                return null;
            if (BinaryPrimitives.ReadUInt64LittleEndian(entry) != hash ||
                ordinal >= _segments.Length || _segments[ordinal] is not { } segment)
            {
                continue;
            }
            var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
            if (segment.Record(offset).Identity.SequenceEqual(identity))
                return new(ordinal, offset);
        }
        return null;
    }

    public void Dispose()
    {
        foreach (var segment in _segments) segment?.Dispose();
    }
}

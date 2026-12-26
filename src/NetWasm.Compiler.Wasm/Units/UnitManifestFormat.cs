// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Writes a store's manifest: its live segments and the index over their units.</summary>
internal static class UnitManifestFormat
{
    public static byte[] Write(IReadOnlyList<UnitManifestSegment> segments,
        IReadOnlyList<UnitManifestEntry> entries, int nextSequence, Guid compile = default)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(entries);
        var slots = 0;
        if (entries.Count != 0)
        {
            slots = 16;
            while (slots < entries.Count * 2) slots <<= 1;
        }
        var index = UnitStoreFormat.ManifestHeaderSize + segments.Count * UnitStoreFormat.ManifestSegmentSize;
        var asked = index + slots * UnitStoreFormat.SlotSize;
        var bytes = new byte[asked + segments.Sum(static segment => segment.AskedQueries.Length + segment.Numbers.Length)];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, UnitStoreFormat.Magic);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], UnitStoreFormat.Version);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..], UnitStoreFormat.ManifestKind);
        BinaryPrimitives.WriteInt32LittleEndian(span[12..], segments.Count);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], entries.Count);
        BinaryPrimitives.WriteInt32LittleEndian(span[20..], slots);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], nextSequence);
        compile.TryWriteBytes(span[UnitStoreFormat.ManifestCompile..]);
        for (var ordinal = 0; ordinal < segments.Count; ordinal++)
        {
            var entry = span[(UnitStoreFormat.ManifestHeaderSize + ordinal * UnitStoreFormat.ManifestSegmentSize)..];
            BinaryPrimitives.WriteInt32LittleEndian(entry, segments[ordinal].Sequence);
            BinaryPrimitives.WriteInt32LittleEndian(entry[4..], segments[ordinal].UnitsAtWrite);
            BinaryPrimitives.WriteInt64LittleEndian(entry[8..], segments[ordinal].Length);
            BinaryPrimitives.WriteInt32LittleEndian(entry[16..], segments[ordinal].QueryCount);
            BinaryPrimitives.WriteInt32LittleEndian(entry[20..], segments[ordinal].Numbers.Length / UnitStoreFormat.NumberValueSize);
            segments[ordinal].Compile.TryWriteBytes(entry[UnitStoreFormat.ManifestSegmentCompile..]);
            segments[ordinal].AskedQueries.CopyTo(span[asked..]);
            asked += segments[ordinal].AskedQueries.Length;
            segments[ordinal].Numbers.CopyTo(span[asked..]);
            asked += segments[ordinal].Numbers.Length;
        }
        for (var slot = 0; slot < slots; slot++)
            BinaryPrimitives.WriteUInt16LittleEndian(span[(index + slot * UnitStoreFormat.SlotSize + 8)..], UnitStoreFormat.EmptySlot);
        var mask = slots - 1;
        foreach (var entry in entries)
        {
            var slot = (int)(entry.Hash & (ulong)mask);
            while (BinaryPrimitives.ReadUInt16LittleEndian(span[(index + slot * UnitStoreFormat.SlotSize + 8)..]) !=
                   UnitStoreFormat.EmptySlot)
            {
                slot = (slot + 1) & mask;
            }
            var target = span.Slice(index + slot * UnitStoreFormat.SlotSize, UnitStoreFormat.SlotSize);
            BinaryPrimitives.WriteUInt64LittleEndian(target, entry.Hash);
            BinaryPrimitives.WriteUInt16LittleEndian(target[8..], checked((ushort)entry.Segment));
            BinaryPrimitives.WriteUInt32LittleEndian(target[12..], checked((uint)entry.Offset));
        }
        return bytes;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Opens the store a manifest describes.</summary>
internal static class UnitStoreReader
{
    // The store a manifest describes, opening each segment it lists; a segment that is
    // missing, of another length or compile, or not a segment leaves its units unfound.
    internal static UnitStore Read(byte[] manifest, Func<int, UnitSegmentMemory?> open)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(open);
        var span = manifest.AsSpan();
        if (!UnitStoreFormat.IsSupported || span.Length < UnitStoreFormat.ManifestHeaderSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(span) != UnitStoreFormat.Magic ||
            BinaryPrimitives.ReadInt32LittleEndian(span[4..]) != UnitStoreFormat.Version ||
            BinaryPrimitives.ReadUInt32LittleEndian(span[8..]) != UnitStoreFormat.ManifestKind)
        {
            return UnitStore.Empty;
        }
        var segmentCount = BinaryPrimitives.ReadInt32LittleEndian(span[12..]);
        var count = BinaryPrimitives.ReadInt32LittleEndian(span[16..]);
        var slots = BinaryPrimitives.ReadInt32LittleEndian(span[20..]);
        var nextSequence = BinaryPrimitives.ReadInt32LittleEndian(span[24..]);
        var index = UnitStoreFormat.ManifestHeaderSize + (long)segmentCount * UnitStoreFormat.ManifestSegmentSize;
        if (segmentCount is < 0 or >= UnitStoreFormat.EmptySlot || count < 0 || slots < 0 ||
            (slots & (slots - 1)) != 0 || index + (long)slots * UnitStoreFormat.SlotSize > span.Length)
        {
            return UnitStore.Empty;
        }
        var asked = new int[segmentCount];
        var numbers = new ReadOnlyMemory<byte>[segmentCount];
        var end = index + (long)slots * UnitStoreFormat.SlotSize;
        for (var ordinal = 0; ordinal < segmentCount; ordinal++)
        {
            var counts = span[(UnitStoreFormat.ManifestHeaderSize + ordinal * UnitStoreFormat.ManifestSegmentSize + 16)..];
            var queries = BinaryPrimitives.ReadInt32LittleEndian(counts);
            var moved = (long)BinaryPrimitives.ReadInt32LittleEndian(counts[4..]) * UnitStoreFormat.NumberValueSize;
            if (queries < 0 || moved < 0 || end + UnitQueryBits.Length(queries) + moved > span.Length) return UnitStore.Empty;
            asked[ordinal] = (int)end;
            end += UnitQueryBits.Length(queries);
            numbers[ordinal] = manifest.AsMemory((int)end, (int)moved);
            end += moved;
        }
        if (end != span.Length) return UnitStore.Empty;
        var segments = new UnitSegment?[segmentCount];
        var unitsAtWrite = new int[segmentCount];
        for (var ordinal = 0; ordinal < segmentCount; ordinal++)
        {
            var entry = span.Slice(UnitStoreFormat.ManifestHeaderSize + ordinal * UnitStoreFormat.ManifestSegmentSize,
                UnitStoreFormat.ManifestSegmentSize);
            var sequence = BinaryPrimitives.ReadInt32LittleEndian(entry);
            unitsAtWrite[ordinal] = BinaryPrimitives.ReadInt32LittleEndian(entry[4..]);
            var length = BinaryPrimitives.ReadInt64LittleEndian(entry[8..]);
            UnitSegmentMemory? memory;
            try
            {
                memory = open(sequence);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                or InvalidDataException or NotSupportedException)
            {
                continue;
            }
            if (memory is null)
                continue;
            if (memory.Length != length)
            {
                memory.Dispose();
                continue;
            }
            var segment = UnitSegmentReader.Read(sequence, memory, numbers[ordinal]);
            if (segment is not null && (segment.QueryCount != BinaryPrimitives.ReadInt32LittleEndian(entry[16..]) ||
                segment.Compile != new Guid(entry.Slice(UnitStoreFormat.ManifestSegmentCompile, UnitCompileStamp.Size))))
            {
                segment.Dispose();
                continue;
            }
            segments[ordinal] = segment;
        }
        return new(manifest, slots, (int)index, segments, unitsAtWrite, asked, count, nextSequence)
        {
            Compile = new(span.Slice(UnitStoreFormat.ManifestCompile, UnitCompileStamp.Size)),
        };
    }
}

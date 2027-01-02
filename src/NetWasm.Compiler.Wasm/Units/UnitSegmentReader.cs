// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Opens a segment over its bytes.</summary>
internal static class UnitSegmentReader
{
    // The segment, or null (with the memory released) when the bytes are not one. The last compile's values of its numbers
    // (UnitSegmentNumbers) are none where it wrote them itself, or as many as the segment has.
    internal static unsafe UnitSegment? Read(int sequence, UnitSegmentMemory memory, ReadOnlyMemory<byte> numbers = default)
    {
        ArgumentNullException.ThrowIfNull(memory);
        if (memory.Length >= UnitStoreFormat.SegmentHeaderSize &&
            Layout(new(memory.Pointer, UnitStoreFormat.SegmentHeaderSize), memory.Length) is { } layout &&
            (numbers.IsEmpty || numbers.Length == (long)layout.NumberCount * UnitStoreFormat.NumberValueSize))
        {
            return new(sequence, memory, layout, numbers);
        }
        memory.Dispose();
        return null;
    }

    private static UnitSegmentLayout? Layout(ReadOnlySpan<byte> header, long length)
    {
        var queryCount = BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
        var strings = BinaryPrimitives.ReadInt64LittleEndian(header[16..]);
        var stringChars = BinaryPrimitives.ReadInt64LittleEndian(header[24..]);
        var blob = BinaryPrimitives.ReadInt64LittleEndian(header[32..]);
        var blobLength = BinaryPrimitives.ReadInt64LittleEndian(header[40..]);
        var queries = BinaryPrimitives.ReadInt64LittleEndian(header[48..]);
        var records = BinaryPrimitives.ReadInt64LittleEndian(header[56..]);
        var numberCount = BinaryPrimitives.ReadInt32LittleEndian(header[64..]);
        var queryIndex = queries + (long)queryCount * UnitStoreFormat.QuerySize;
        var numbers = queryIndex + UnitQueryIndexFormat.Length(queryCount);
        return BinaryPrimitives.ReadUInt32LittleEndian(header) != UnitStoreFormat.Magic ||
            BinaryPrimitives.ReadInt32LittleEndian(header[4..]) != UnitStoreFormat.Version ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[8..]) != UnitStoreFormat.SegmentKind ||
            queryCount < 0 || numberCount < 0 || strings < UnitStoreFormat.SegmentHeaderSize || stringChars < 0 ||
            blob < strings + stringChars * 2 || blobLength < 0 || queries < blob + blobLength ||
            records < numbers + (long)numberCount * UnitStoreFormat.NumberSize || records > length
            ? null
            : new(queryCount, strings, stringChars, blob, blobLength, queries, queryIndex, numbers, numberCount, records)
            {
                Compile = new(header.Slice(UnitStoreFormat.SegmentCompile, UnitCompileStamp.Size)),
            };
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>One immutable segment, read in place.</summary>
internal sealed unsafe class UnitSegment : IDisposable
{
    private readonly UnitSegmentLayout _layout;
    private readonly byte* _data;
    private readonly long _length;
    private UnitSegmentMemory? _memory;

    // The layout is the memory's own, as UnitSegmentReader checked it.
    internal UnitSegment(int sequence, UnitSegmentMemory memory, UnitSegmentLayout layout)
    {
        ArgumentNullException.ThrowIfNull(memory);
        Sequence = sequence;
        _memory = memory;
        _data = memory.Pointer;
        _length = memory.Length;
        _layout = layout;
        Marks = new(layout.QueryCount);
    }

    internal int Sequence { get; }
    internal long Length => _length;
    internal int QueryCount => _layout.QueryCount;
    internal long RecordsOffset => _layout.Records;

    // Per query, for the current compile: whether its recorded answer still holds.
    internal UnitQueryMarks Marks { get; }

    internal ReadOnlySpan<byte> Bytes(long offset, int length)
    {
        ObjectDisposedException.ThrowIf(_memory is null, this);
        if (offset < 0 || length < 0 || offset > _length - length)
            throw new InvalidDataException("A unit segment is truncated or corrupt.");
        return new ReadOnlySpan<byte>(_data + offset, length);
    }

    internal ReadOnlySpan<char> String(long reference)
    {
        ObjectDisposedException.ThrowIf(_memory is null, this);
        var (offset, length) = UnitStoreFormat.Unpack(reference);
        if (offset < 0 || length < 0 || offset > _layout.StringChars - length)
            throw new InvalidDataException("A unit segment string is out of range.");
        return new ReadOnlySpan<char>(_data + _layout.Strings + offset * 2L, length);
    }

    internal ReadOnlySpan<byte> Blob(long reference)
    {
        var (offset, length) = UnitStoreFormat.Unpack(reference);
        if (offset < 0 || length < 0 || offset > _layout.BlobLength - length)
            throw new InvalidDataException("A unit segment body is out of range.");
        return Bytes(_layout.Blob + offset, length);
    }

    internal UnitRecord Record(int offset) => new(this, offset);

    internal UnitQuery Query(int id)
    {
        var bytes = QueryBytes(id);
        var value = BinaryPrimitives.ReadInt64LittleEndian(bytes[32..]);
        return new((UnitQueryKind)BinaryPrimitives.ReadUInt16LittleEndian(bytes),
            String(BinaryPrimitives.ReadInt64LittleEndian(bytes[8..])),
            new(BinaryPrimitives.ReadUInt64LittleEndian(bytes[16..]),
                BinaryPrimitives.ReadUInt64LittleEndian(bytes[24..])),
            value == 0 ? default
                : (bytes[2] & UnitStoreFormat.SharedTailFlag) != 0 ? Joined(Blob(value)) : Blob(value));
    }

    // The query of a kind and key, or none.
    internal int? FindQuery(UnitQueryKind kind, ReadOnlySpan<char> key)
    {
        var slots = UnitQueryIndexFormat.Slots(QueryCount);
        var hash = UnitStoreFormat.HashOf(kind, key);
        var slot = (long)hash & (slots - 1);
        for (var probe = 0L; probe < slots; probe++, slot = (slot + 1) & (slots - 1))
        {
            var entry = Bytes(_layout.QueryIndex + slot * UnitStoreFormat.QuerySlotSize, UnitStoreFormat.QuerySlotSize);
            var id = BinaryPrimitives.ReadInt32LittleEndian(entry) - 1;
            if (id < 0) return null;
            if (BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]) != (uint)(hash >> 32)) continue;
            if (Asks(id, kind, key)) return id;
        }
        return null;
    }

    private bool Asks(int id, UnitQueryKind kind, ReadOnlySpan<char> key)
    {
        var query = QueryBytes(id);
        return (UnitQueryKind)BinaryPrimitives.ReadUInt16LittleEndian(query) == kind &&
            String(BinaryPrimitives.ReadInt64LittleEndian(query[8..])).SequenceEqual(key);
    }

    private ReadOnlySpan<byte> QueryBytes(int id) => (uint)id < (uint)QueryCount
        ? Bytes(_layout.Queries + (long)id * UnitStoreFormat.QuerySize, UnitStoreFormat.QuerySize)
        : throw new InvalidDataException("A unit refers to a query its segment does not hold.");

    // A value stored as a head and a shared tail, as one answer again.
    private byte[] Joined(ReadOnlySpan<byte> head)
    {
        if (head.Length < UnitStoreFormat.TailReferenceSize)
            throw new InvalidDataException("A unit answer's shared tail reference is missing.");
        var at = head.Length - UnitStoreFormat.TailReferenceSize;
        var tail = Blob(BinaryPrimitives.ReadInt64LittleEndian(head[at..]));
        var joined = new byte[at + tail.Length];
        head[..at].CopyTo(joined);
        tail.CopyTo(joined.AsSpan(at));
        return joined;
    }

    public void Dispose()
    {
        _memory?.Dispose();
        _memory = null;
    }
}

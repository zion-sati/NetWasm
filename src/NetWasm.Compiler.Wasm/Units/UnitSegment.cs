// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>One immutable segment, read in place.</summary>
internal sealed unsafe class UnitSegment : IDisposable
{
    private readonly UnitSegmentLayout _layout;
    private readonly byte* _data;
    private readonly long _length;
    // The orders read so far, by where they are: thousands of units share one, of thousands of numbers.
    private readonly ConcurrentDictionary<long, ImmutableArray<ProgramNumber>> _orders = [];
    private UnitSegmentMemory? _memory;

    // The layout is the memory's own, as UnitSegmentReader checked it.
    internal UnitSegment(int sequence, UnitSegmentMemory memory, UnitSegmentLayout layout, ReadOnlyMemory<byte> numbers = default)
    {
        ArgumentNullException.ThrowIfNull(memory);
        Sequence = sequence;
        _memory = memory;
        _data = memory.Pointer;
        _length = memory.Length;
        _layout = layout;
        Marks = new(layout.QueryCount);
        Numbers = new(this, layout.NumberCount, numbers);
    }

    internal int Sequence { get; }
    internal long Length => _length;
    // The compile that wrote it.
    internal Guid Compile => _layout.Compile;

    internal int QueryCount => _layout.QueryCount;
    internal long RecordsOffset => _layout.Records;

    // Per query, for the current compile: whether its recorded answer still holds.
    internal UnitQueryMarks Marks { get; }

    // The values of the program's numbers in its answers.
    internal UnitSegmentNumbers Numbers { get; }

    internal int NumberCount => _layout.NumberCount;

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

    // The order of numbers there, as it was written.
    internal ImmutableArray<ProgramNumber> Order(long reference) =>
        _orders.GetOrAdd(reference, static (place, segment) => UnitOrderCodec.Read(segment.Blob(place)), this);

    internal UnitRecord Record(int offset) => new(this, offset);

    // A number of an answer, as the segment was written.
    internal UnitEncodedNumber Number(int index)
    {
        var bytes = (uint)index < (uint)NumberCount
            ? Bytes(_layout.Numbers + (long)index * UnitStoreFormat.NumberSize, UnitStoreFormat.NumberSize)
            : throw new InvalidDataException("A unit refers to a number its segment does not hold.");
        return new(BinaryPrimitives.ReadInt32LittleEndian(bytes),
            new((ProgramNumberKind)bytes[8], BinaryPrimitives.ReadInt32LittleEndian(bytes[4..])));
    }

    internal UnitNumberRange NumbersOf(int id)
    {
        var bytes = QueryBytes(id);
        return new(BinaryPrimitives.ReadInt32LittleEndian(bytes[40..]), BinaryPrimitives.ReadInt32LittleEndian(bytes[44..]));
    }

    // This compile's answer to a query: whether the one recorded holds, but for its numbers, which are this compile's from now on.
    internal int Take(int id, UnitAnswer answer)
    {
        var range = NumbersOf(id);
        if (answer.Fingerprint != FingerprintOf(QueryBytes(id)) || answer.Numbers.Length != range.Count) return UnitQueryMarks.Changed;
        Numbers.Give(range, answer.Numbers.AsSpan());
        for (var index = range.Start; index < range.Start + range.Count; index++)
        {
            if (Numbers.Now(index) != Number(index).Number.Value) return UnitQueryMarks.Renumbered;
        }
        return UnitQueryMarks.Valid;
    }

    // A query with its answer, whose numbers are this compile's where it gave them, and the last one's elsewhere.
    internal UnitQuery Query(int id)
    {
        var bytes = QueryBytes(id);
        var value = BinaryPrimitives.ReadInt64LittleEndian(bytes[32..]);
        var encoded = value == 0 ? default
            : (bytes[2] & UnitStoreFormat.SharedTailFlag) != 0 ? Joined(Blob(value)) : Blob(value);
        var numbers = CurrentNumbers(NumbersOf(id));
        return new((UnitQueryKind)BinaryPrimitives.ReadUInt16LittleEndian(bytes),
            String(BinaryPrimitives.ReadInt64LittleEndian(bytes[8..])), FingerprintOf(bytes),
            Numbers.HasMoved ? Renumbered(encoded, numbers) : encoded, numbers);
    }

    private ImmutableArray<UnitEncodedNumber> CurrentNumbers(UnitNumberRange range)
    {
        if (range.Count == 0) return [];
        var numbers = ImmutableArray.CreateBuilder<UnitEncodedNumber>(range.Count);
        for (var index = range.Start; index < range.Start + range.Count; index++)
        {
            var written = Number(index);
            numbers.Add(written with { Number = new(written.Number.Kind, Numbers.Now(index)) });
        }
        return numbers.MoveToImmutable();
    }

    // An encoded answer with its numbers as given.
    private static ReadOnlySpan<byte> Renumbered(ReadOnlySpan<byte> encoded, ImmutableArray<UnitEncodedNumber> numbers)
    {
        if (encoded.IsEmpty || numbers.IsEmpty) return encoded;
        var bytes = encoded.ToArray();
        foreach (var (position, number) in numbers)
        {
            if (position < 0 || position > bytes.Length - sizeof(int)) throw new InvalidDataException("A segment places a number outside its answer.");
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(position), number.Value);
        }
        return bytes;
    }

    private static UnitFingerprint FingerprintOf(ReadOnlySpan<byte> query) =>
        new(BinaryPrimitives.ReadUInt64LittleEndian(query[16..]), BinaryPrimitives.ReadUInt64LittleEndian(query[24..]));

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

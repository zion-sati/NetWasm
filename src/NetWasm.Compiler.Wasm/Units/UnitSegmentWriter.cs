// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Builds one segment. Every unit in a segment was checked against the same compile, so a
/// query has one answer in it and is stored once; a unit whose answer disagrees is refused.
/// </summary>
internal sealed class UnitSegmentWriter
{
    // The format's offsets into a section are 32-bit.
    internal const long SectionLimit = int.MaxValue;

    // Each section grows in chunks, never as one array, so a segment may approach its 32-bit offsets'
    // limit (issue 229).
    private readonly UnitChunkedBuffer<char> _strings = new(1 << 19);
    private readonly Dictionary<string, long> _interned = new(StringComparer.Ordinal);
    private readonly UnitChunkedBuffer<byte> _blob;
    private readonly UnitSegmentOrders _orders;
    private readonly UnitChunkedBuffer<byte> _queries = new(1 << 16);
    private readonly UnitChunkedBuffer<byte> _numbers = new(1 << 16);
    private readonly Dictionary<(UnitQueryKind Kind, long Key), (int Id, UnitAnswer Answer)> _queryIds = [];
    // The encoded answers of the queries the unit being added stores first.
    private readonly Dictionary<(UnitQueryKind Kind, long Key), UnitEncodedAnswer?> _pendingAnswers = [];
    // Each shared answer tail the segment holds, by its bytes, and where it is.
    private readonly Dictionary<byte[], long> _tails = new(UnitTailComparer.Instance);
    // The same by the memory a tail is in, which most answers of one share, so its bytes are not read for each.
    private readonly Dictionary<ReadOnlyMemory<byte>, long> _tailsInMemory = [];
    private readonly List<ulong> _queryHashes = [];
    private readonly UnitChunkedBuffer<byte> _records = new(1 << 20);
    private readonly HashSet<string> _identities = new(StringComparer.Ordinal);
    private readonly List<(ulong Hash, int Offset)> _entries = [];
    // The answers Prepare encoded for the units about to be added, by query and answer, each with the unit that asks it
    // first: the unit whose Add would encode it.
    private Dictionary<(UnitQueryKind Kind, string Key, UnitAnswer Answer), (string Unit, UnitEncodedAnswer? Answer)>? _prepared;
    // The interned keys and query ids Prepare found for each dependency list it was given, by list. A segment's interned
    // keys and queries only grow, so what it held then it still holds, and Add looks up only the rest.
    private Dictionary<ImmutableArray<UnitDependency>, (long[] Keys, int[] Ids)>? _preparedKeys;

    // A prepared key the segment did not hold, a query it did not hold, and one it held with another answer.
    private const long NotInterned = -1;
    private const int NotHeld = -1;
    private const int HeldWithAnotherAnswer = -2;

    private readonly long _sectionLimit;

    internal UnitSegmentWriter(long sectionLimit = SectionLimit)
    {
        _sectionLimit = sectionLimit;
        _blob = new(1 << 20);
        _orders = new(_blob);
    }

    // The compile that writes the segment.
    internal Guid Compile { get; init; }

    internal int Count => _entries.Count;

    internal int QueryCount => _queryHashes.Count;

    private int NumberCount => (int)(_numbers.WrittenCount / UnitStoreFormat.NumberSize);

    // The units in the segment by identity hash and record offset.
    internal IReadOnlyList<(ulong Hash, int Offset)> Entries => _entries;

    // The segment's length once written.
    internal long Length => Align8(Align8(UnitStoreFormat.SegmentHeaderSize + _strings.WrittenCount * 2L) +
        _blob.WrittenCount) + _queries.WrittenCount + UnitQueryIndexFormat.Length(QueryCount) +
        Align8(_numbers.WrittenCount) + _records.WrittenCount;

    internal bool Add(CompiledUnit unit) => Add(unit, out _);

    // Adds a unit, or declines it: full when it would take a section past its 32-bit offsets, so
    // another segment can take it; otherwise refused (already held, or an answer that disagrees).
    internal bool Add(CompiledUnit unit, out bool full)
    {
        ArgumentNullException.ThrowIfNull(unit);
        full = false;
        if (_identities.Contains(unit.Identity) || unit.Parameters.Length > ushort.MaxValue || unit.MoreResults.Length > byte.MaxValue)
            return false;
        if (!TryKeys(unit.Dependencies, out var keys, out var ids))
            return false;
        var rootMapDependencies = unit.RootMap is null ? [] : unit.RootMapDependencies;
        if (!TryKeys(rootMapDependencies, out var rootMapKeys, out var rootMapIds))
            return false;
        var rootMap = unit.RootMap ?? [];
        var groupWords = GroupWords(unit.ExceptionGroups);
        var (answerCount, answerBytes, answerNumbers) = PendingAnswers(unit.Identity, unit.Dependencies, keys, ids);
        var (rootMapAnswerCount, rootMapAnswerBytes, rootMapAnswerNumbers) = PendingAnswers(unit.Identity, rootMapDependencies, rootMapKeys, rootMapIds);
        var size = UnitStoreFormat.FixedRecordSize + UnitStoreFormat.Align8(unit.Parameters.Length + unit.MoreResults.Length) +
            (long)unit.Relocations.Length * UnitStoreFormat.RelocationSize +
            UnitStoreFormat.Align8(keys.Length * 4) + (long)unit.BlockEmissionCounts.Count * UnitStoreFormat.BlockSize +
            UnitStoreFormat.Align8(Math.Max(0, groupWords) * 4) + UnitStoreFormat.Align8(rootMapKeys.Length * 4) +
            (long)unit.CallSites.Length * UnitStoreFormat.CallSiteSize;
        // Every section the unit grows stays within its 32-bit offsets, or the unit goes to another segment.
        if (_records.WrittenCount + size > _sectionLimit ||
            _blob.WrittenCount + (long)unit.Body.Length + rootMap.Length + UnitCodeNumbersCodec.MaximumLength(unit.Numbers) +
                _orders.Room(unit.Numbers.Orders) + answerBytes + rootMapAnswerBytes > _sectionLimit ||
            _numbers.WrittenCount + (answerNumbers + rootMapAnswerNumbers) * UnitStoreFormat.NumberSize > _sectionLimit ||
            _strings.WrittenCount + StringChars(unit) > _sectionLimit ||
            (long)QueryCount + answerCount + rootMapAnswerCount > _sectionLimit)
        {
            _pendingAnswers.Clear();
            full = true;
            return false;
        }
        var offset = (int)_records.WrittenCount;
        var record = _records.GetSpan((int)size)[..(int)size];
        record.Clear();
        WriteRef(record, 0, Intern(unit.Identity));
        BinaryPrimitives.WriteUInt64LittleEndian(record[8..], unit.Input.First);
        BinaryPrimitives.WriteUInt64LittleEndian(record[16..], unit.Input.Second);
        BinaryPrimitives.WriteInt32LittleEndian(record[24..], unit.InstructionCount);
        record[28] = (byte)unit.Result;
        record[29] = (byte)((unit.IsAggressiveInlining ? 1 : 0) | (unit.IsNoInlining ? 2 : 0) |
            (unit.RootMap is not null ? 4 : 0));
        BinaryPrimitives.WriteUInt16LittleEndian(record[30..], (ushort)unit.Parameters.Length);
        WriteRef(record, 32, Intern(unit.FunctionName));
        WriteRef(record, 40, Intern(unit.EnvironmentKey));
        var body = (int)_blob.WrittenCount;
        _blob.Write(unit.Body.AsSpan());
        WriteRef(record, 48, UnitStoreFormat.Pack(body, unit.Body.Length));
        BinaryPrimitives.WriteInt32LittleEndian(record[56..], unit.Relocations.Length);
        BinaryPrimitives.WriteInt32LittleEndian(record[60..], keys.Length);
        BinaryPrimitives.WriteInt32LittleEndian(record[64..], unit.BlockEmissionCounts.Count);
        BinaryPrimitives.WriteInt32LittleEndian(record[68..], groupWords);
        if (unit.RootMap is not null)
        {
            var map = (int)_blob.WrittenCount;
            _blob.Write(rootMap.AsSpan());
            WriteRef(record, 72, UnitStoreFormat.Pack(map, rootMap.Length));
        }
        var codeNumbers = UnitCodeNumbersCodec.Write(unit.Numbers, _orders.Place);
        if (codeNumbers.Length != 0)
        {
            WriteRef(record, 96, UnitStoreFormat.Pack((int)_blob.WrittenCount, codeNumbers.Length));
            _blob.Write(codeNumbers);
        }
        BinaryPrimitives.WriteInt32LittleEndian(record[80..], rootMapKeys.Length);
        record[84] = (byte)unit.MoreResults.Length;
        BinaryPrimitives.WriteInt32LittleEndian(record[88..], unit.CallSites.Length);
        var at = UnitStoreFormat.FixedRecordSize;
        for (var index = 0; index < unit.Parameters.Length; index++)
            record[at + index] = (byte)unit.Parameters[index];
        for (var index = 0; index < unit.MoreResults.Length; index++)
            record[at + unit.Parameters.Length + index] = (byte)unit.MoreResults[index];
        at += UnitStoreFormat.Align8(unit.Parameters.Length + unit.MoreResults.Length);
        foreach (var relocation in unit.Relocations)
        {
            BinaryPrimitives.WriteInt32LittleEndian(record[at..], relocation.Offset);
            record[at + 4] = (byte)relocation.Length;
            record[at + 5] = (byte)relocation.Space;
            record[at + 6] = relocation.IsSigned33 ? (byte)1 : (byte)0;
            WriteRef(record, at + 8, Intern(relocation.Symbol));
            at += UnitStoreFormat.RelocationSize;
        }
        for (var index = 0; index < keys.Length; index++, at += 4)
        {
            BinaryPrimitives.WriteInt32LittleEndian(record[at..],
                ids[index] >= 0 ? ids[index] : QueryId(unit.Dependencies[index], keys[index]));
        }
        at = UnitStoreFormat.FixedRecordSize + UnitStoreFormat.Align8(unit.Parameters.Length + unit.MoreResults.Length) +
            unit.Relocations.Length * UnitStoreFormat.RelocationSize + UnitStoreFormat.Align8(keys.Length * 4);
        foreach (var (block, count) in unit.BlockEmissionCounts)
        {
            BinaryPrimitives.WriteInt32LittleEndian(record[at..], block);
            BinaryPrimitives.WriteInt32LittleEndian(record[(at + 4)..], count);
            at += UnitStoreFormat.BlockSize;
        }
        if (unit.ExceptionGroups is { } groups)
        {
            foreach (var group in groups)
            {
                foreach (var word in new[] { group.Id, group.Parent, group.TryOffset, group.TryLength, group.Regions.Length })
                {
                    BinaryPrimitives.WriteInt32LittleEndian(record[at..], word);
                    at += 4;
                }
                foreach (var region in group.Regions)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(record[at..], region);
                    at += 4;
                }
            }
        }
        var callSites = (int)size - unit.CallSites.Length * UnitStoreFormat.CallSiteSize;
        for (var index = 0; index < unit.CallSites.Length; index++)
            BinaryPrimitives.WriteInt64LittleEndian(record[(callSites + index * UnitStoreFormat.CallSiteSize)..], unit.CallSites[index]);
        at = callSites - UnitStoreFormat.Align8(rootMapKeys.Length * 4);
        for (var index = 0; index < rootMapKeys.Length; index++, at += 4)
        {
            BinaryPrimitives.WriteInt32LittleEndian(record[at..],
                rootMapIds[index] >= 0 ? rootMapIds[index] : QueryId(rootMapDependencies[index], rootMapKeys[index]));
        }
        _records.Advance((int)size);
        _pendingAnswers.Clear();
        _identities.Add(unit.Identity);
        _entries.Add((UnitStoreFormat.HashOf(unit.Identity), offset));
        return true;
    }

    // The segment's bytes in one sequential write.
    internal void WriteTo(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        var strings = (long)UnitStoreFormat.SegmentHeaderSize;
        var blob = Align8(strings + _strings.WrittenCount * 2L);
        var queries = Align8(blob + _blob.WrittenCount);
        var numbers = queries + _queries.WrittenCount + UnitQueryIndexFormat.Length(QueryCount);
        var records = numbers + Align8(_numbers.WrittenCount);
        Span<byte> header = stackalloc byte[UnitStoreFormat.SegmentHeaderSize];
        BinaryPrimitives.WriteUInt32LittleEndian(header, UnitStoreFormat.Magic);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], UnitStoreFormat.Version);
        BinaryPrimitives.WriteUInt32LittleEndian(header[8..], UnitStoreFormat.SegmentKind);
        BinaryPrimitives.WriteInt32LittleEndian(header[12..], QueryCount);
        BinaryPrimitives.WriteInt64LittleEndian(header[16..], strings);
        BinaryPrimitives.WriteInt64LittleEndian(header[24..], _strings.WrittenCount);
        BinaryPrimitives.WriteInt64LittleEndian(header[32..], blob);
        BinaryPrimitives.WriteInt64LittleEndian(header[40..], _blob.WrittenCount);
        BinaryPrimitives.WriteInt64LittleEndian(header[48..], queries);
        BinaryPrimitives.WriteInt64LittleEndian(header[56..], records);
        BinaryPrimitives.WriteInt32LittleEndian(header[64..], NumberCount);
        header[68..].Clear();
        Compile.TryWriteBytes(header[UnitStoreFormat.SegmentCompile..]);
        Span<byte> padding = stackalloc byte[8];
        padding.Clear();
        destination.Write(header);
        _strings.WriteTo(destination);
        destination.Write(padding[..(int)(blob - strings - _strings.WrittenCount * 2L)]);
        _blob.WriteTo(destination);
        destination.Write(padding[..(int)(queries - blob - _blob.WrittenCount)]);
        _queries.WriteTo(destination);
        destination.Write(UnitQueryIndexFormat.Write(_queryHashes));
        _numbers.WriteTo(destination);
        destination.Write(padding[..(int)(records - numbers - _numbers.WrittenCount)]);
        _records.WriteTo(destination);
    }

    // Each query's interned key and, when the segment holds the query, its id (else -1), found once for the unit's
    // checks, its pending answers and its record; false when a query this segment holds answered differently.
    // A list Prepare was given starts from what it found, and looks up only the keys and queries the segment did not
    // hold then.
    private bool TryKeys(ImmutableArray<UnitDependency> dependencies, out long[] keys, out int[] ids)
    {
        var prepared = false;
        if (dependencies.Length != 0 && _preparedKeys is not null && _preparedKeys.Remove(dependencies, out var found))
        {
            (keys, ids, prepared) = (found.Keys, found.Ids, true);
        }
        else
        {
            (keys, ids) = (new long[dependencies.Length], new int[dependencies.Length]);
        }
        for (var index = 0; index < keys.Length; index++)
        {
            if (prepared && ids[index] != NotHeld)
            {
                if (ids[index] == HeldWithAnotherAnswer) return false;
                continue;
            }
            var dependency = dependencies[index];
            if (!prepared || keys[index] == NotInterned) keys[index] = Intern(dependency.Key);
            ids[index] = NotHeld;
            if (_queryIds.TryGetValue((dependency.Kind, keys[index]), out var known))
            {
                if (known.Answer != dependency.Answer) return false;
                ids[index] = known.Id;
            }
        }
        return true;
    }

    private static int GroupWords(ImmutableArray<UnitExceptionGroup>? groups)
    {
        if (groups is not { } list) return -1;
        var words = 0;
        foreach (var group in list) words += 5 + group.Regions.Length;
        return words;
    }

    // The encodings of the answers the segment does not yet hold, which QueryId then writes: their
    // count, bytes and numbers, so Add can check that they fit before it writes anything.
    private (int Count, long Bytes, long Numbers) PendingAnswers(string unit, ImmutableArray<UnitDependency> dependencies, long[] keys,
        int[] ids)
    {
        var (count, bytes, numbers) = (0, 0L, 0L);
        for (var index = 0; index < keys.Length; index++)
        {
            if (ids[index] >= 0) continue;
            var dependency = dependencies[index];
            var query = (dependency.Kind, keys[index]);
            if (_pendingAnswers.ContainsKey(query))
                continue;
            // An answer is looked up here once its first asker is added or declined, and serves no later unit, so the
            // lookup takes it out.
            var encoded = _prepared is not null &&
                _prepared.Remove((dependency.Kind, dependency.Key, dependency.Answer), out var prepared) &&
                string.Equals(prepared.Unit, unit, StringComparison.Ordinal)
                    ? prepared.Answer
                    : UnitAnswerCodec.Encode(dependency.Kind, dependency.Key, dependency.Value);
            _pendingAnswers.Add(query, encoded);
            count++;
            numbers += dependency.Answer.Numbers.Length;
            // At most the whole answer and a tail reference, when its tail is new.
            bytes += encoded is { } answer ? answer.Length + UnitStoreFormat.TailReferenceSize : 0;
        }
        return (count, bytes, numbers);
    }

    // Finds, on all cores, the keys and queries of the dependency lists of the units about to be added that the segment
    // already holds, and encodes the answers those units will need and the segment does not hold, so Add takes them
    // rather than looking each up and encoding it in turn. Each is encoded from the first unit that asks it, the
    // one whose Add would encode it: an answer's fingerprint names a type by its canonical name, while its encoding
    // also writes the type's stack kind, so another unit's equal answer could encode differently. A unit that is not
    // the first (the first was declined or not added) encodes its own, as before. Prepare only reads the segment.
    internal void Prepare(IReadOnlyList<(string Identity, ImmutableArray<UnitDependency> Dependencies)> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        _prepared = null;
        _preparedKeys = null;
        var found = new (long[] Keys, int[] Ids)?[units.Count];
        var first = new ConcurrentDictionary<(UnitQueryKind Kind, string Key, UnitAnswer Answer), (int Unit, int Dependency)>();
        NetWasm.Compiler.Core.OrderedParallel.For(units.Count, unit =>
        {
            var dependencies = units[unit].Dependencies;
            if (dependencies.IsDefaultOrEmpty) return;
            var (keys, ids) = Find(dependencies);
            found[unit] = (keys, ids);
            for (var index = 0; index < dependencies.Length; index++)
            {
                var dependency = dependencies[index];
                if (dependency.Value is null or UnitEncodedValue || ids[index] != NotHeld) continue;
                first.AddOrUpdate((dependency.Kind, dependency.Key, dependency.Answer), static (_, asker) => asker,
                    static (_, known, asker) => asker.Unit < known.Unit ? asker : known, (Unit: unit, Dependency: index));
            }
        });
        var queries = first.ToArray();
        var encoded = NetWasm.Compiler.Core.OrderedParallel.Map(queries.Length, index =>
        {
            var (unit, position) = queries[index].Value;
            var dependency = units[unit].Dependencies[position];
            return UnitAnswerCodec.Encode(dependency.Kind, dependency.Key, dependency.Value);
        });
        _prepared = new(queries.Length);
        for (var index = 0; index < queries.Length; index++)
            _prepared.Add(queries[index].Key, (units[queries[index].Value.Unit].Identity, encoded[index]));
        _preparedKeys = new(units.Count);
        for (var unit = 0; unit < units.Count; unit++)
        {
            if (found[unit] is { } keys) _preparedKeys.TryAdd(units[unit].Dependencies, keys);
        }
    }

    // Each dependency's interned key and query id as the segment holds them (NotInterned, NotHeld, or
    // HeldWithAnotherAnswer); reads only.
    private (long[] Keys, int[] Ids) Find(ImmutableArray<UnitDependency> dependencies)
    {
        var keys = new long[dependencies.Length];
        var ids = new int[dependencies.Length];
        for (var index = 0; index < keys.Length; index++)
        {
            var dependency = dependencies[index];
            keys[index] = _interned.TryGetValue(dependency.Key, out var key) ? key : NotInterned;
            ids[index] = keys[index] == NotInterned || !_queryIds.TryGetValue((dependency.Kind, key), out var known)
                ? NotHeld
                : known.Answer == dependency.Answer ? known.Id : HeldWithAnotherAnswer;
        }
        return (keys, ids);
    }

    // The characters of the unit's strings the segment may not yet hold, as an upper bound.
    private static long StringChars(CompiledUnit unit)
    {
        var chars = (long)unit.Identity.Length + unit.FunctionName.Length + unit.EnvironmentKey.Length;
        foreach (var relocation in unit.Relocations) chars += relocation.Symbol.Length;
        foreach (var dependency in unit.Dependencies) chars += dependency.Key.Length;
        if (unit.RootMap is not null)
        {
            foreach (var dependency in unit.RootMapDependencies) chars += dependency.Key.Length;
        }
        return chars;
    }

    // A query's id in the segment, writing it, with its answer's value, the first time.
    private int QueryId(UnitDependency dependency, long key)
    {
        var (kind, answer) = (dependency.Kind, dependency.Answer);
        if (_queryIds.TryGetValue((kind, key), out var known))
            return known.Id;
        var value = 0L;
        var flags = (byte)0;
        if (_pendingAnswers[(kind, key)] is { Length: > 0 } encoded)
        {
            var head = encoded.Head.Span;
            if (!encoded.Tail.IsEmpty)
            {
                // The site's own head, then where its shared tail is, written once per segment.
                var reference = Tail(encoded);
                value = UnitStoreFormat.Pack((int)_blob.WrittenCount, head.Length + UnitStoreFormat.TailReferenceSize);
                _blob.Write(head);
                Span<byte> written = stackalloc byte[UnitStoreFormat.TailReferenceSize];
                BinaryPrimitives.WriteInt64LittleEndian(written, reference);
                _blob.Write(written);
                flags = UnitStoreFormat.SharedTailFlag;
            }
            else
            {
                value = UnitStoreFormat.Pack((int)_blob.WrittenCount, head.Length);
                _blob.Write(head);
            }
        }
        var id = QueryCount;
        _queryHashes.Add(UnitStoreFormat.HashOf(kind, dependency.Key));
        var query = _queries.GetSpan(UnitStoreFormat.QuerySize)[..UnitStoreFormat.QuerySize];
        query.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(query, (ushort)kind);
        query[2] = flags;
        BinaryPrimitives.WriteInt64LittleEndian(query[8..], key);
        BinaryPrimitives.WriteUInt64LittleEndian(query[16..], answer.Fingerprint.First);
        BinaryPrimitives.WriteUInt64LittleEndian(query[24..], answer.Fingerprint.Second);
        BinaryPrimitives.WriteInt64LittleEndian(query[32..], value);
        BinaryPrimitives.WriteInt32LittleEndian(query[40..], NumberCount);
        BinaryPrimitives.WriteInt32LittleEndian(query[44..], answer.Numbers.Length);
        _queries.Advance(UnitStoreFormat.QuerySize);
        WriteNumbers(dependency, _pendingAnswers[(kind, key)]);
        _queryIds[(kind, key)] = (id, answer);
        return id;
    }

    // The numbers of an answer: where its encoding, if it has one, holds each. Emission and the encoding must name the same
    // ones, or a later compile would not see that one it reads has moved.
    private void WriteNumbers(UnitDependency dependency, UnitEncodedAnswer? encoded)
    {
        var numbers = dependency.Answer.Numbers;
        if (encoded is { } value && !value.Numbers.Select(static number => number.Number).SequenceEqual(numbers))
        {
            throw new InvalidOperationException(
                $"The answer to {dependency.Kind} '{dependency.Key}' is encoded with other numbers than it was recorded with.");
        }
        for (var index = 0; index < numbers.Length; index++)
        {
            var bytes = _numbers.GetSpan(UnitStoreFormat.NumberSize)[..UnitStoreFormat.NumberSize];
            bytes.Clear();
            BinaryPrimitives.WriteInt32LittleEndian(bytes, encoded is { } holder ? holder.Numbers[index].Position : -1);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], numbers[index].Value);
            bytes[8] = (byte)numbers[index].Kind;
            _numbers.Advance(UnitStoreFormat.NumberSize);
        }
    }

    // An answer's tail's place in the blob, writing it the first time. One the segment has is found by its memory, or by its
    // bytes in place: copying each to look it up allocated gigabytes.
    private long Tail(UnitEncodedAnswer answer)
    {
        if (answer.SharesTail && _tailsInMemory.TryGetValue(answer.Tail, out var reference)) return reference;
        var tails = _tails.GetAlternateLookup<ReadOnlySpan<byte>>();
        var tail = answer.Tail.Span;
        if (!tails.TryGetValue(tail, out reference))
        {
            reference = UnitStoreFormat.Pack((int)_blob.WrittenCount, tail.Length);
            _blob.Write(tail);
            tails.TryAdd(tail, reference);
        }
        if (answer.SharesTail) _tailsInMemory.Add(answer.Tail, reference);
        return reference;
    }

    private long Intern(string value)
    {
        if (_interned.TryGetValue(value, out var reference))
            return reference;
        reference = UnitStoreFormat.Pack((int)_strings.WrittenCount, value.Length);
        _strings.Write(value.AsSpan());
        _interned[value] = reference;
        return reference;
    }

    private static long Align8(long value) => (value + 7) & ~7L;

    private static void WriteRef(Span<byte> record, int at, long reference) =>
        BinaryPrimitives.WriteInt64LittleEndian(record[at..], reference);
}

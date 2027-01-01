// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO.Hashing;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The unit store's binary layout, little-endian. A store is a manifest and immutable
/// segments. Strings are UTF-16 so they are read as spans of char in place; a string or
/// body reference packs {offset, length} into 64 bits.
///
/// Segment: a 96-byte header (magic, version, kind, query count, then the offsets of the
/// string table, its length in chars, the body blob, its length, the query table and the
/// records, then the number count, and at 80 the ID of the compile that wrote it); the string table; the blob; queries of 48 bytes (kind u16, flags, pad, key ref,
/// answer fingerprint, answer ref, first number i32, number count i32), then an open-addressing index of them by kind and
/// key, 8-byte slots (the id plus 1, 0 for an empty slot, and the hash's upper half); the program's numbers in the answers,
/// 12 bytes each (its place in the encoded answer or -1, its value, its kind; padded to 8); records. A record is 104 fixed bytes
/// (identity ref, input fingerprint, instruction count, result, flags, parameter count, function name ref, environment key
/// ref, body ref, relocation, query and block counts, exception-group words, root map ref, root-map query count, further result
/// count, call site count, and at 96 the ref of the body's own numbers, UnitCodeNumbersCodec, which
/// refer to orders elsewhere in the blob, UnitOrderCodec, each there once), then
/// parameters (u8, padded to 8), relocations of 16 bytes (offset i32, length, space, signed,
/// pad, symbol ref), query ids (u32, padded to 8), blocks (block i32, count i32) and the
/// method's exception groups as i32 words (padded to 8): per group its id, parent (-1 for
/// none), try offset and length, clause count and each clause's index among the body's
/// exception regions, in the order planning enumerates them. -1 words: the method cannot
/// stand in for its structured form (filter clauses, or clauses that are not regions).
/// Then the ids of the queries the method's root-map analysis made (u32, padded to 8); the
/// root map itself is a body-blob reference at 72, present when flag 4 is set.
///
/// Manifest: a 48-byte header (magic, version, kind, segment count, unit count, slot
/// count, next sequence, and at 32 the ID of the compile that wrote it); segments of 40 bytes (sequence, units when written,
/// length, query count, number count or 0, the ID in the segment);
/// an open-addressing index of 16-byte slots (XXH3-64 of the identity's UTF-16 bytes,
/// segment ordinal u16 with 0xFFFF for an empty slot, pad, record offset u32); then per
/// segment a bit for each of its queries that a listed unit asks (padded to 8): the answers of
/// the others may be an earlier compile's. After a segment's bits, where a compile moved numbers since it was written, the
/// value of each of its numbers (i32).
/// </summary>
internal static class UnitStoreFormat
{
    public const uint Magic = 0x5554574E; // "NWTU"
    // Raised whenever the queries units record change, so older units, validated against
    // other queries or numbering them otherwise, are not restored.
    public const int Version = 39;
    public const uint SegmentKind = 1;
    public const uint ManifestKind = 2;
    public const int SegmentHeaderSize = 96;
    public const int SegmentCompile = 80;
    public const int ManifestHeaderSize = 48;
    public const int ManifestCompile = 32;
    public const int ManifestSegmentSize = 40;
    public const int ManifestSegmentCompile = 24;
    public const int SlotSize = 16;
    public const int FixedRecordSize = 104;
    public const int RelocationSize = 16;
    public const int QuerySize = 48;
    public const int QuerySlotSize = 8;
    // One of the program's numbers in an answer: its place in the encoding, its value and what it is of.
    public const int NumberSize = 12;
    // What a manifest holds of a number: its value.
    public const int NumberValueSize = 4;
    // A query's flags (its byte 2): its value is a head ending in a reference to a tail the
    // segment stores once for every answer that ends in it (issue 229).
    public const byte SharedTailFlag = 1;
    public const int TailReferenceSize = 8;
    public const int BlockSize = 8;
    public const int CallSiteSize = 8;
    public const ushort EmptySlot = ushort.MaxValue;

    // Strings are read in the host's UTF-16; every supported host is little-endian.
    public static bool IsSupported => BitConverter.IsLittleEndian;

    public static ulong HashOf(ReadOnlySpan<char> text) =>
        XxHash3.HashToUInt64(MemoryMarshal.AsBytes(text));

    public static ulong HashOf(UnitQueryKind kind, ReadOnlySpan<char> key) =>
        XxHash3.HashToUInt64(MemoryMarshal.AsBytes(key), (long)kind);

    public static int Align8(int value) => (value + 7) & ~7;

    public static long Pack(int offset, int length) => (uint)offset | ((long)length << 32);

    public static (int Offset, int Length) Unpack(long reference) =>
        ((int)(uint)reference, (int)(reference >>> 32));
}

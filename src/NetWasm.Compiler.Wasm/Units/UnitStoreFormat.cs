// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO.Hashing;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The unit store's binary layout (v5), little-endian. A store is a manifest and immutable
/// segments. Strings are UTF-16 so they are read as spans of char in place; a string or
/// body reference packs {offset, length} into 64 bits.
///
/// Segment: a 64-byte header (magic, version, kind, query count, then the offsets of the
/// string table, its length in chars, the body blob, its length, the query table and the
/// records); the string table; the blob; queries of 32 bytes (kind u16, pad, key ref,
/// answer); records. A record is 72 fixed bytes (identity ref, input fingerprint,
/// instruction count, result, flags, parameter count, function name ref, environment key
/// ref, body ref, relocation, query and block counts, exception-group words), then
/// parameters (u8, padded to 8), relocations of 16 bytes (offset i32, length, space, signed,
/// pad, symbol ref), query ids (u32, padded to 8), blocks (block i32, count i32) and the
/// method's exception groups as i32 words (padded to 8): per group its id, parent (-1 for
/// none), try offset and length, clause count and each clause's index among the body's
/// exception regions, in the order planning enumerates them. -1 words: the method cannot
/// stand in for its structured form (filter clauses, or clauses that are not regions).
/// Then the ids of the queries the method's root-map analysis made (u32, padded to 8); the
/// root map itself is a body-blob reference at 72, present when flag 4 is set.
///
/// Manifest: a 32-byte header (magic, version, kind, segment count, unit count, slot
/// count, next sequence); segments of 16 bytes (sequence, units when written, length);
/// an open-addressing index of 16-byte slots (XXH3-64 of the identity's UTF-16 bytes,
/// segment ordinal u16 with 0xFFFF for an empty slot, pad, record offset u32).
/// </summary>
internal static class UnitStoreFormat
{
    public const uint Magic = 0x5554574E; // "NWTU"
    // Raised whenever the queries units record change, so older units, validated against
    // other queries or numbering them otherwise, are not restored.
    public const int Version = 30;
    public const uint SegmentKind = 1;
    public const uint ManifestKind = 2;
    public const int SegmentHeaderSize = 64;
    public const int ManifestHeaderSize = 32;
    public const int ManifestSegmentSize = 16;
    public const int SlotSize = 16;
    public const int FixedRecordSize = 96;
    public const int RelocationSize = 16;
    public const int QuerySize = 40;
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

    public static int Align8(int value) => (value + 7) & ~7;

    public static long Pack(int offset, int length) => (uint)offset | ((long)length << 32);

    public static (int Offset, int Length) Unpack(long reference) =>
        ((int)(uint)reference, (int)(reference >>> 32));
}

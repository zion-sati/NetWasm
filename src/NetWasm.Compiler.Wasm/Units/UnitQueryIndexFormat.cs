// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A segment's index of its queries: slots probed one after another from a query's hash.</summary>
internal static class UnitQueryIndexFormat
{
    // At most half full, so a query the segment does not hold is found missing after a few slots.
    public static long Slots(int queries)
    {
        if (queries == 0) return 0;
        var slots = 16L;
        while (slots < queries * 2L) slots <<= 1;
        return slots;
    }

    public static long Length(int queries) => Slots(queries) * UnitStoreFormat.QuerySlotSize;

    // The index of queries numbered in the order of their hashes.
    public static byte[] Write(IReadOnlyList<ulong> hashes)
    {
        ArgumentNullException.ThrowIfNull(hashes);
        var bytes = new byte[Length(hashes.Count)];
        var mask = Slots(hashes.Count) - 1;
        for (var id = 0; id < hashes.Count; id++)
        {
            var slot = (long)hashes[id] & mask;
            while (Id(bytes, slot) >= 0) slot = (slot + 1) & mask;
            var entry = bytes.AsSpan((int)(slot * UnitStoreFormat.QuerySlotSize));
            BinaryPrimitives.WriteInt32LittleEndian(entry, id + 1);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[4..], (uint)(hashes[id] >> 32));
        }
        return bytes;
    }

    // The query a slot holds, or -1 for an empty one.
    private static int Id(ReadOnlySpan<byte> index, long slot) =>
        BinaryPrimitives.ReadInt32LittleEndian(index[(int)(slot * UnitStoreFormat.QuerySlotSize)..]) - 1;
}

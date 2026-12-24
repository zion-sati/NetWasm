// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>How many bytes a unit's record takes, by the counts its head gives.</summary>
internal static class UnitRecordSize
{
    internal static int Of(ReadOnlySpan<byte> head)
    {
        var parameters = BinaryPrimitives.ReadUInt16LittleEndian(head[30..]) + head[84];
        var relocations = (long)BinaryPrimitives.ReadInt32LittleEndian(head[56..]);
        var queries = (long)BinaryPrimitives.ReadInt32LittleEndian(head[60..]);
        var blocks = (long)BinaryPrimitives.ReadInt32LittleEndian(head[64..]);
        var groupWords = (long)Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(head[68..]));
        var rootMapQueries = (long)BinaryPrimitives.ReadInt32LittleEndian(head[80..]);
        var callSites = (long)BinaryPrimitives.ReadInt32LittleEndian(head[88..]);
        if (relocations < 0 || queries < 0 || blocks < 0 || rootMapQueries < 0 || callSites < 0)
            throw new InvalidDataException("A unit record is corrupt.");
        var size = UnitStoreFormat.FixedRecordSize + UnitStoreFormat.Align8(parameters) +
            relocations * UnitStoreFormat.RelocationSize + ((queries * 4 + 7) & ~7L) +
            blocks * UnitStoreFormat.BlockSize + ((groupWords * 4 + 7) & ~7L) + ((rootMapQueries * 4 + 7) & ~7L) +
            callSites * UnitStoreFormat.CallSiteSize;
        return size <= int.MaxValue ? (int)size : throw new InvalidDataException("A unit record is corrupt.");
    }
}

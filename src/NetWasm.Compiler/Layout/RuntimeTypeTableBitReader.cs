// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;

namespace NetWasm.Compiler.Layout;

// Reads the fields of a stream in the order RuntimeTypeTableBitWriter wrote them, from any place in it.
internal ref struct RuntimeTypeTableBitReader(ReadOnlySpan<byte> bytes, long position)
{
    private readonly ReadOnlySpan<byte> _bytes = bytes;
    private long _position = position;

    // The stream's padding holds the bytes past its last field (RuntimeTypeTableBitWriter.ToBytes).
    internal uint Read(int width)
    {
        if (width == 0) return 0;
        var value = BinaryPrimitives.ReadUInt64LittleEndian(_bytes[(int)(_position >> 3)..]) >> (int)(_position & 7);
        _position += width;
        return (uint)(value & ((1UL << width) - 1));
    }

    internal void Skip(long bits) => _position += bits;
}

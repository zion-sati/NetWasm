// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Writes integers as the compiler encodes them: minimal LEB128.</summary>
internal static class UnitLeb128
{
    internal const int MaximumLength = 10;

    internal static int WriteUnsigned(uint value, Span<byte> destination)
    {
        var length = 0;
        do
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            destination[length++] = value == 0 ? next : (byte)(next | 0x80);
        }
        while (value != 0);
        return length;
    }

    internal static int WriteSigned(long value, Span<byte> destination)
    {
        var length = 0;
        while (true)
        {
            var next = (byte)(value & 0x7F);
            value >>= 7;
            // The last byte's sign bit (0x40) says what the rest are.
            if (value == ((next & 0x40) == 0 ? 0 : -1))
            {
                destination[length++] = next;
                return length;
            }
            destination[length++] = (byte)(next | 0x80);
        }
    }
}

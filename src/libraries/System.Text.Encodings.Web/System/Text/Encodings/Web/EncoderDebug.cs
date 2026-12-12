// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System.Text.Encodings.Web;

internal static class Debug
{
    internal static void Assert(bool condition, string? message = null) { }
    internal static void Fail(string? message) { }
}

internal static class EncoderHexConverter
{
    // Uppercase hex digits computed without a table, as upstream's HexConverter does.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void ToBytesBuffer(byte value, Span<byte> buffer, int startingIndex = 0)
    {
        uint difference = (((uint)value & 0xF0U) << 4) + ((uint)value & 0x0FU) - 0x8989U;
        uint packedResult = (((uint)(-(int)difference) & 0x7070U) >> 4) + difference + 0xB9B9U;
        buffer[startingIndex + 1] = (byte)packedResult;
        buffer[startingIndex] = (byte)(packedResult >> 8);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void ToCharsBuffer(byte value, Span<char> buffer, int startingIndex = 0)
    {
        uint difference = (((uint)value & 0xF0U) << 4) + ((uint)value & 0x0FU) - 0x8989U;
        uint packedResult = (((uint)(-(int)difference) & 0x7070U) >> 4) + difference + 0xB9B9U;
        buffer[startingIndex + 1] = (char)(packedResult & 0xFF);
        buffer[startingIndex] = (char)(packedResult >> 8);
    }

    // The low nibble's uppercase hex digit, as upstream's HexConverter.ToCharUpper (the HTML encoder's &#xH; form).
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static char ToCharUpper(int value)
    {
        value &= 0xF;
        value += '0';
        if (value > '9')
        {
            value += 'A' - ('9' + 1);
        }

        return (char)value;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System.Text.Encodings.Web;

// No-op stand-ins for System.Diagnostics.Debug, which the upstream encoder sources call. The library is built without
// DEBUG, so the upstream calls would compile away anyway; these keep the sources unchanged.
internal static class Debug
{
    internal static void Assert(bool condition, string? message = null) { }
    internal static void Fail(string? message) { }
}

// The encoders' hexadecimal digits, standing in for upstream's internal HexConverter (uppercase only, which is all the
// encoders use). The digits are computed rather than read from a lookup table, as upstream computes them: on NetWasm a
// static table costs a static-field read and a bounds check per digit, and the escapers write two to six digits for
// every escaped char. The methods are AggressiveInlining, as upstream's are, because at the Oz level NetWasm only
// inlines calls made inside loops and the escapers call these from straight-line code.
internal static class EncoderHexConverter
{
    // Writes value's two uppercase hex digits as bytes at buffer[startingIndex] and buffer[startingIndex + 1].
    //
    // This is upstream's branch-free arithmetic (HexConverter.ToBytesBuffer in dotnet/runtime). It puts the high nibble
    // in bits 8-15 and the low nibble in bits 0-7, then adds the gap between '9' and 'A' to each nibble of 10 or more,
    // so that each byte becomes '0'-'9' or 'A'-'F'. The tests check every byte value against desktop .NET.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void ToBytesBuffer(byte value, Span<byte> buffer, int startingIndex = 0)
    {
        uint difference = (((uint)value & 0xF0U) << 4) + ((uint)value & 0x0FU) - 0x8989U;
        uint packedResult = (((uint)(-(int)difference) & 0x7070U) >> 4) + difference + 0xB9B9U;
        buffer[startingIndex + 1] = (byte)packedResult;
        buffer[startingIndex] = (byte)(packedResult >> 8);
    }

    // Writes value's two uppercase hex digits as chars, as ToBytesBuffer does for bytes.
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

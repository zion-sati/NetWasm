// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace System
{
    public static partial class MemoryExtensions
    {
        // An ordinal comparison of a span of chars with a literal of at most 16 chars, unrolled as .NET's JIT unrolls it
        // (impSpanEqualsOrStartsWith): the compiler calls these in place of SequenceEqual, StartsWith and EndsWith of two
        // spans of chars, and of Equals, StartsWith and EndsWith with StringComparison.Ordinal, where one span is a
        // literal's (OrdinalLiteralSpanComparisonRewriter). The arguments are String.OrdinalLiteral0 to 16's: the
        // comparison, the literal's length in chars and its first and last chunks. A span is never null, so Equal tests
        // only the length, and InstanceEqual is not used.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral0(ReadOnlySpan<char> value, OrdinalLiteralComparison comparison) =>
            OrdinalLiteralFits(value, comparison, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral2(ReadOnlySpan<char> value, OrdinalLiteralComparison comparison, int length, int first, int last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value, comparison, length);
            return ((Unsafe.ReadUnaligned<ushort>(ref data) ^ first) |
                (Unsafe.ReadUnaligned<ushort>(ref Unsafe.Add(ref data, length * sizeof(char) - sizeof(ushort))) ^ last)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral4(ReadOnlySpan<char> value, OrdinalLiteralComparison comparison, int length, int first, int last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value, comparison, length);
            return ((Unsafe.ReadUnaligned<int>(ref data) ^ first) |
                (Unsafe.ReadUnaligned<int>(ref Unsafe.Add(ref data, length * sizeof(char) - sizeof(int))) ^ last)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral8(ReadOnlySpan<char> value, OrdinalLiteralComparison comparison, int length, long first, long last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value, comparison, length);
            return ((Unsafe.ReadUnaligned<long>(ref data) ^ first) |
                (Unsafe.ReadUnaligned<long>(ref Unsafe.Add(ref data, length * sizeof(char) - sizeof(long))) ^ last)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral16(
            ReadOnlySpan<char> value, OrdinalLiteralComparison comparison, int length, Vector128<byte> first, Vector128<byte> last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value, comparison, length);
            return ((Vector128.LoadUnsafe(ref data) ^ first) |
                (Vector128.LoadUnsafe(ref data, (nuint)(length * sizeof(char) - Vector128<byte>.Count)) ^ last)) ==
                Vector128<byte>.Zero;
        }

        // Whether the span can match: equal in length for Equal, at least as long for StartsWith and EndsWith.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool OrdinalLiteralFits(ReadOnlySpan<char> value, OrdinalLiteralComparison comparison, int length) =>
            comparison == OrdinalLiteralComparison.Equal ? value.Length == length : value.Length >= length;

        // Where the literal is compared: the span's first char, or for EndsWith the first of its last `length`.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ref byte OrdinalLiteralStart(ReadOnlySpan<char> value, OrdinalLiteralComparison comparison, int length) =>
            ref Unsafe.Add(ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(value)),
                comparison == OrdinalLiteralComparison.EndsWith ? (value.Length - length) * sizeof(char) : 0);
    }
}

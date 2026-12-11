// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace System
{
    // How a string is compared with a literal (String.OrdinalLiteral0 to OrdinalLiteral16). Equal answers false for a
    // null string, as string.Equals(a, b) does; the others are instance calls on the string, which throw
    // NullReferenceException for a null one.
    internal enum OrdinalLiteralComparison
    {
        Equal = 0,
        InstanceEqual = 1,
        StartsWith = 2,
        EndsWith = 3,
    }

    public sealed partial class String
    {
        // An ordinal comparison of a string with a literal of at most 16 chars, unrolled as .NET's JIT unrolls it
        // (impUtf16StringComparison): the compiler calls these in place of ==, !=, Equals, and of Equals, StartsWith
        // and EndsWith with StringComparison.Ordinal, where one side is a literal (OrdinalLiteralComparisonRewriter).
        // It passes the literal's length in chars and its first and last chunks of 2, 4, 8 or 16 bytes, the widest
        // chunk the literal fills; the two overlap where the literal is shorter than two chunks. Inlined, the
        // comparison kind and the length are constants, so what is left is a length test and two loads.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral0(string? value, OrdinalLiteralComparison comparison) =>
            OrdinalLiteralFits(value, comparison, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral2(string? value, OrdinalLiteralComparison comparison, int length, int first, int last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value!, comparison, length);
            return ((Unsafe.ReadUnaligned<ushort>(ref data) ^ first) |
                (Unsafe.ReadUnaligned<ushort>(ref Unsafe.Add(ref data, length * sizeof(char) - sizeof(ushort))) ^ last)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral4(string? value, OrdinalLiteralComparison comparison, int length, int first, int last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value!, comparison, length);
            return ((Unsafe.ReadUnaligned<int>(ref data) ^ first) |
                (Unsafe.ReadUnaligned<int>(ref Unsafe.Add(ref data, length * sizeof(char) - sizeof(int))) ^ last)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral8(string? value, OrdinalLiteralComparison comparison, int length, long first, long last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value!, comparison, length);
            return ((Unsafe.ReadUnaligned<long>(ref data) ^ first) |
                (Unsafe.ReadUnaligned<long>(ref Unsafe.Add(ref data, length * sizeof(char) - sizeof(long))) ^ last)) == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool OrdinalLiteral16(
            string? value, OrdinalLiteralComparison comparison, int length, Vector128<byte> first, Vector128<byte> last)
        {
            if (!OrdinalLiteralFits(value, comparison, length))
            {
                return false;
            }
            ref var data = ref OrdinalLiteralStart(value!, comparison, length);
            return ((Vector128.LoadUnsafe(ref data) ^ first) |
                (Vector128.LoadUnsafe(ref data, (nuint)(length * sizeof(char) - Vector128<byte>.Count)) ^ last)) ==
                Vector128<byte>.Zero;
        }

        // Whether the string can match: equal in length for Equal and InstanceEqual, at least as long for StartsWith and EndsWith.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool OrdinalLiteralFits(string? value, OrdinalLiteralComparison comparison, int length) =>
            comparison switch
            {
                OrdinalLiteralComparison.Equal => value is not null && value.Length == length,
                OrdinalLiteralComparison.InstanceEqual => value!.Length == length,
                _ => value!.Length >= length,
            };

        // Where the literal is compared: the string's first char, or for EndsWith the first of its last `length`.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ref byte OrdinalLiteralStart(string value, OrdinalLiteralComparison comparison, int length) =>
            ref Unsafe.Add(ref Unsafe.As<char, byte>(ref value.GetRawStringData()),
                comparison == OrdinalLiteralComparison.EndsWith ? (value.Length - length) * sizeof(char) : 0);
    }
}

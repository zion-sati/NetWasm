// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Buffers;
using System.Runtime.CompilerServices;

namespace System.Text.Unicode
{
    // UTF-8 to UTF-16 and back, one character after another.
    public static partial class Utf8
    {
        // What is read where there is no character: a sequence that is wrong, and one that ends too early. Either may be replaced.
        private const int Invalid = -1;
        private const int Incomplete = -2;
        private const int Replacement = 0xFFFD;

        public static OperationStatus ToUtf16(ReadOnlySpan<byte> source, Span<char> destination, out int bytesRead, out int charsWritten,
            bool replaceInvalidSequences = true, bool isFinalBlock = true)
        {
            int invalid = replaceInvalidSequences ? Replacement : Invalid;
            int incomplete = isFinalBlock ? invalid : Incomplete;
            bool replacesAll = replaceInvalidSequences && isFinalBlock;
            var status = OperationStatus.Done;
            int read = 0;
            int written = 0;
            while (read < source.Length)
            {
                int character = ReadCharacter(source, read, invalid, incomplete, out int length);
                if (!replacesAll && character < 0)
                {
                    status = character == Incomplete ? OperationStatus.NeedMoreData : OperationStatus.InvalidData;
                    break;
                }
                int units = character < 0x10000 ? 1 : 2;
                if (units > destination.Length - written)
                {
                    status = OperationStatus.DestinationTooSmall;
                    break;
                }
                if (units == 1)
                {
                    destination[written] = (char)character;
                }
                else
                {
                    destination[written] = (char)(0xD7C0 + (character >> 10));
                    destination[written + 1] = (char)(0xDC00 | character & 0x3FF);
                }
                read += length;
                written += units;
            }
            bytesRead = read;
            charsWritten = written;
            return status;
        }

        // Inlined, as a caller that replaces what is wrong then has no code for anything else.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static OperationStatus FromUtf16(ReadOnlySpan<char> source, Span<byte> destination, out int charsRead, out int bytesWritten,
            bool replaceInvalidSequences = true, bool isFinalBlock = true)
        {
            int invalid = replaceInvalidSequences ? Replacement : Invalid;
            int incomplete = isFinalBlock ? invalid : Incomplete;
            bool replacesAll = replaceInvalidSequences && isFinalBlock;
            var status = OperationStatus.Done;
            int read = 0;
            int written = 0;
            while (read < source.Length)
            {
                int character = ReadCharacter(source, read, invalid, incomplete, out int units);
                if (!replacesAll && character < 0)
                {
                    status = character == Incomplete ? OperationStatus.NeedMoreData : OperationStatus.InvalidData;
                    break;
                }
                int length = character < 0x80 ? 1 : character < 0x800 ? 2 : character < 0x10000 ? 3 : 4;
                if (length > destination.Length - written)
                {
                    status = OperationStatus.DestinationTooSmall;
                    break;
                }
                for (int place = length - 1; place > 0; place--)
                {
                    destination[written + place] = (byte)(0x80 | character & 0x3F);
                    character >>= 6;
                }
                destination[written] = (byte)(length == 1 ? character : 0xF00 >> length | character);
                read += units;
                written += length;
            }
            charsRead = read;
            bytesWritten = written;
            return status;
        }

        // The length of a wrong sequence is that of the longest beginning of a right one, and at least 1: one U+FFFD stands for it.
        private static int ReadCharacter(ReadOnlySpan<byte> source, int start, int invalid, int incomplete, out int length)
        {
            int first = source[start];
            length = 1;
            if (first < 0x80) return first;
            if (first < 0xC2 || first > 0xF4) return invalid;
            int following = first < 0xE0 ? 1 : first < 0xF0 ? 2 : 3;
            int character = first & 0x3F >> following;
            do
            {
                if (length == source.Length - start) return incomplete;
                int next = source[start + length];
                if ((next & 0xC0) != 0x80) return invalid;
                character = character << 6 | next & 0x3F;
                // The second byte shows a longer sequence than the character needs, half of a surrogate pair, and more than U+10FFFF.
                if (length == 1 && (following == 2 && (character < 0x20 || character >> 5 == 0x1B) ||
                    following == 3 && (character < 0x10 || character >= 0x110))) return invalid;
            }
            while (length++ < following);
            return character;
        }

        private static int ReadCharacter(ReadOnlySpan<char> source, int start, int invalid, int incomplete, out int length)
        {
            int first = source[start];
            length = 1;
            if (!char.IsSurrogate((char)first)) return first;
            if (char.IsLowSurrogate((char)first)) return invalid;
            if (start == source.Length - 1) return incomplete;
            int second = source[start + 1] - 0xDC00;
            if ((uint)second >= 0x400) return invalid;
            length = 2;
            return 0x10000 + (first - 0xD800 << 10) + second;
        }
    }
}

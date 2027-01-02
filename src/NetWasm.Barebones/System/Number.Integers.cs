// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    // Integers and their text, as UTF-16 or UTF-8. .NET's own code for it is fast and has 450 bytes of tables, which is more than all
    // of this.
    internal static unsafe partial class Number
    {
        internal static uint Magnitude(int value) => unchecked((uint)(value < 0 ? -value : value));
        internal static ulong Magnitude(long value) => unchecked((ulong)(value < 0 ? -value : value));

        internal static bool TryWriteDecimal<TChar>(uint value, bool negative, int digits, Span<TChar> destination, out int written)
        {
            int length = 1;
            for (uint rest = value; rest >= 10; rest /= 10) length++;
            if (!TryStart(negative, Math.Max(length, digits), destination, out written)) return false;
            for (int index = written - 1; index >= (negative ? 1 : 0); index--)
            {
                Put(destination, index, '0' + value % 10);
                value /= 10;
            }
            return true;
        }

        internal static bool TryWriteDecimal<TChar>(ulong value, bool negative, int digits, Span<TChar> destination, out int written)
        {
            int length = 1;
            for (ulong rest = value; rest >= 10; rest /= 10) length++;
            if (!TryStart(negative, Math.Max(length, digits), destination, out written)) return false;
            for (int index = written - 1; index >= (negative ? 1 : 0); index--)
            {
                Put(destination, index, '0' + (uint)(value % 10));
                value /= 10;
            }
            return true;
        }

        // G, D, X and B with their number of digits. `bits` is the number as X and B write it.
        internal static bool TryFormat<TChar>(uint magnitude, bool negative, uint bits, ReadOnlySpan<char> format, Span<TChar> destination,
            out int written)
        {
            var kind = ReadFormat(format, out var digits);
            return IsDecimal(kind, digits)
                ? TryWriteDecimal(magnitude, negative, digits, destination, out written)
                : TryWriteBits(bits, kind, digits, destination, out written);
        }

        internal static bool TryFormat<TChar>(ulong magnitude, bool negative, ulong bits, ReadOnlySpan<char> format, Span<TChar> destination,
            out int written)
        {
            var kind = ReadFormat(format, out var digits);
            return IsDecimal(kind, digits)
                ? TryWriteDecimal(magnitude, negative, digits, destination, out written)
                : TryWriteBits(bits, kind, digits, destination, out written);
        }

        private static bool IsDecimal(char kind, int digits) => (kind | 0x20) == 'd' || (kind | 0x20) == 'g' && digits <= 0;

        // The letter and the number after it, or -1 without one.
        private static char ReadFormat(ReadOnlySpan<char> format, out int digits)
        {
            digits = -1;
            if (format.IsEmpty) return 'G';
            for (int index = 1; index < format.Length; index++)
            {
                uint digit = format[index] - (uint)'0';
                if (digit > 9 || digits > 99_999_999) TrapRuntime.Trap();
                digits = Math.Max(digits, 0) * 10 + (int)digit;
            }
            return format[0];
        }

        private static bool TryWriteBits<TChar>(ulong value, char kind, int digits, Span<TChar> destination, out int written)
        {
            int shift = (kind | 0x20) == 'b' ? 1 : 4;
            if (shift == 4 && (kind | 0x20) != 'x') TrapRuntime.Trap();
            int length = 1;
            for (ulong rest = value >> shift; rest != 0; rest >>= shift) length++;
            if (!TryStart(false, Math.Max(length, digits), destination, out written)) return false;
            for (int index = written - 1; index >= 0; index--)
            {
                uint digit = (uint)value & (1u << shift) - 1;
                Put(destination, index, digit < 10 ? '0' + digit : (uint)(kind - 'X' + 'A' - 10) + digit);
                value >>= shift;
            }
            return true;
        }

        // Writes the sign when it and the digits fit.
        private static bool TryStart<TChar>(bool negative, int digits, Span<TChar> destination, out int written)
        {
            int length = negative ? digits + 1 : digits;
            bool fits = length <= destination.Length;
            written = fits ? length : 0;
            if (fits && negative) Put(destination, 0, '-');
            return fits;
        }

        private static void Put<TChar>(Span<TChar> destination, int index, uint character) =>
            destination[index] = Character<TChar>((int)character);

        internal static TChar Character<TChar>(int character) => typeof(TChar) == typeof(char)
            ? Unsafe.BitCast<char, TChar>((char)character)
            : Unsafe.BitCast<byte, TChar>((byte)character);

        // The number's two's complement. `highestBits` is the highest that a number in hexadecimal or binary may be.
        internal static bool TryParse<TChar>(ReadOnlySpan<TChar> text, NumberStyles style, ulong highest, ulong highestNegative,
            ulong highestBits, out ulong result)
        {
            const NumberStyles Bits = NumberStyles.AllowHexSpecifier | NumberStyles.AllowBinarySpecifier;
            if ((style & ~(NumberStyles.Integer | Bits)) != 0) TrapRuntime.Trap();
            result = 0;
            int index = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0)
            {
                while (IsWhite(At(text, index))) index++;
            }
            bool negative = false;
            if ((style & NumberStyles.AllowLeadingSign) != 0 && At(text, index) is '-' or '+')
            {
                negative = At(text, index++) == '-';
            }
            uint numberBase = (style & NumberStyles.AllowHexSpecifier) != 0 ? 16u : (style & NumberStyles.AllowBinarySpecifier) != 0 ? 2u : 10u;
            ulong limit = numberBase != 10 ? highestBits : negative ? highestNegative : highest;
            int first = index;
            ulong value = 0;
            bool fits = true;
            for (uint digit; (digit = Digit(At(text, index))) < numberBase; index++)
            {
                fits = fits && value <= limit / numberBase && digit <= limit - value * numberBase;
                value = value * numberBase + digit;
            }
            if (index == first) return false;
            if ((style & NumberStyles.AllowTrailingWhite) != 0)
            {
                while (IsWhite(At(text, index))) index++;
            }
            while (index < text.Length && At(text, index) == 0) index++;
            if (index != text.Length || !fits) return false;
            result = negative ? 0 - value : value;
            return true;
        }

        // No character's number is -1, which stands for the end.
        private static int At<TChar>(ReadOnlySpan<TChar> text, int index)
        {
            if (index >= text.Length) return -1;
            TChar character = text[index];
            return typeof(TChar) == typeof(char) ? Unsafe.BitCast<TChar, char>(character) : Unsafe.BitCast<TChar, byte>(character);
        }

        private static bool IsWhite(int character) => character == ' ' || (uint)(character - '\t') <= '\r' - '\t';

        internal static uint Digit(int character)
        {
            uint digit = unchecked((uint)(character - '0'));
            uint letter = unchecked((uint)((character | 0x20) - 'a'));
            return digit <= 9 ? digit : letter <= 5 ? letter + 10 : 99;
        }
    }
}

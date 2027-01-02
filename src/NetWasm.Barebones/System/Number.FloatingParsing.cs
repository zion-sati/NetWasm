// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace System
{
    // The double or the float that a text, as UTF-16 or UTF-8, is nearest to.
    internal static unsafe partial class Number
    {
        private const NumberStyles FloatingStyles = NumberStyles.Float | NumberStyles.AllowThousands;

        internal static bool TryParse<TChar>(ReadOnlySpan<TChar> text, NumberStyles style, out double result)
        {
            bool valid = TryParseFloating(text, style, 52, 0x7FF, out var bits);
            result = BitConverter.UInt64BitsToDouble(bits);
            return valid;
        }

        internal static bool TryParse<TChar>(ReadOnlySpan<TChar> text, NumberStyles style, out float result)
        {
            bool valid = TryParseFloating(text, style, 23, 0xFF, out var bits);
            result = BitConverter.UInt32BitsToSingle((uint)bits | (uint)(bits >> 63) << 31);
            return valid;
        }

        // The number's bits, with its sign in the highest of the 64.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryParseFloating<TChar>(ReadOnlySpan<TChar> text, NumberStyles style, int fractionBits, int highestExponent,
            out ulong bits)
        {
            if ((style & ~FloatingStyles) != 0) TrapRuntime.Trap();
            bits = 0;
            int index = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0) SkipWhite(text, ref index);
            bool negative = false;
            if ((style & NumberStyles.AllowLeadingSign) != 0 && At(text, index) is '-' or '+')
            {
                negative = At(text, index++) == '-';
            }

            byte* memory = stackalloc byte[MostDigits];
            var digits = new DecimalDigits(memory, MostDigits);
            if (TryReadDigits(text, style, ref index, ref digits))
            {
                if ((style & NumberStyles.AllowExponent) != 0) digits.Point += ReadExponent(text, ref index);
                bits = digits.ToFloating(fractionBits, highestExponent);
            }
            else
            {
                return TryReadSymbol(text, (ulong)highestExponent << fractionBits, 1UL << fractionBits - 1, out bits);
            }
            if (negative) bits |= 1UL << 63;
            if (TryReadEnd(text, style, index)) return true;
            bits = 0;
            return false;
        }

        // False without a digit.
        private static bool TryReadDigits<TChar>(ReadOnlySpan<TChar> text, NumberStyles style, ref int index, ref DecimalDigits digits)
        {
            bool any = false;
            bool afterPoint = false;
            for (; ; index++)
            {
                int character = At(text, index);
                if ((uint)(character - '0') <= 9)
                {
                    any = true;
                    digits.Add(character - '0', afterPoint);
                }
                else if (character == '.' && !afterPoint && (style & NumberStyles.AllowDecimalPoint) != 0)
                {
                    afterPoint = true;
                }
                else if (character != ',' || !any || afterPoint || (style & NumberStyles.AllowThousands) == 0)
                {
                    break;
                }
            }
            return any;
        }

        // Without digits, the letter isn't part of the number.
        private static int ReadExponent<TChar>(ReadOnlySpan<TChar> text, ref int index)
        {
            const int Most = 99_999;
            if ((At(text, index) | 0x20) != 'e') return 0;
            int next = index + 1;
            int sign = At(text, next);
            if (sign is '-' or '+') next++;
            int first = next;
            int exponent = 0;
            for (uint digit; (digit = (uint)(At(text, next) - '0')) <= 9; next++) exponent = Math.Min(exponent * 10 + (int)digit, Most);
            if (next == first) return 0;
            index = next;
            return sign == '-' ? -exponent : exponent;
        }

        // Every style takes these, with white space and a sign.
        private static bool TryReadSymbol<TChar>(ReadOnlySpan<TChar> text, ulong infinity, ulong nan, out ulong bits)
        {
            int index = 0;
            SkipWhite(text, ref index);
            int sign = At(text, index);
            if (sign is '-' or '+') index++;
            bits = 1UL << 63 | infinity | nan;
            if (TryReadWord(text, "Infinity", ref index)) bits = sign == '-' ? 1UL << 63 | infinity : infinity;
            else if (!TryReadWord(text, "NaN", ref index)) index = text.Length + 1;
            SkipWhite(text, ref index);
            if (index == text.Length) return true;
            bits = 0;
            return false;
        }

        private static bool TryReadWord<TChar>(ReadOnlySpan<TChar> text, string word, ref int index)
        {
            for (int place = 0; place < word.Length; place++)
            {
                if ((At(text, index + place) | 0x20) != (word[place] | 0x20)) return false;
            }
            index += word.Length;
            return true;
        }

        private static void SkipWhite<TChar>(ReadOnlySpan<TChar> text, ref int index)
        {
            while (IsWhite(At(text, index))) index++;
        }

        private static bool TryReadEnd<TChar>(ReadOnlySpan<TChar> text, NumberStyles style, int index)
        {
            if ((style & NumberStyles.AllowTrailingWhite) != 0) SkipWhite(text, ref index);
            while (At(text, index) == 0) index++;
            return index == text.Length;
        }
    }
}

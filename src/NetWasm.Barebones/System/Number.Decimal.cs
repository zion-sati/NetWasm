// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    // The text of a decimal, and its conversions from and to floating-point numbers.
    internal static unsafe partial class Number
    {
        internal const int DecimalPrecision = 29;

        // A decimal has 29 digits. One more says how to round it, and the last whether anything comes after that.
        private const int DecimalTextDigits = DecimalPrecision + 2;

        // The digits with a zero after them, for the methods shared with NetWasm.CoreLib.
        internal ref struct NumberBuffer
        {
            internal byte* DigitsPtr;
            internal int DigitsCount;
            internal int Scale;
            internal bool IsNegative;

            internal readonly bool HasNonZeroTail => false;

            [Conditional("DEBUG_BAREBONES_LIBRARY")]
            internal readonly void CheckConsistency() { }
        }

        internal static void ThrowDecimalOverflowException() => TrapRuntime.Trap();

        private static byte* UInt32ToDecChars(byte* bufferEnd, uint value, int digits)
        {
            while (--digits >= 0 || value != 0)
            {
                *--bufferEnd = (byte)('0' + value % 10);
                value /= 10;
            }
            return bufferEnd;
        }

        private static DecimalDigits ReadDigits(decimal value, byte* memory)
        {
            var number = new NumberBuffer { DigitsPtr = memory };
            DecimalToNumber(ref value, ref number);
            return new DecimalDigits(memory, DecimalPrecision) { Length = number.DigitsCount, Point = number.Scale };
        }

        // All its digits and those of its scale, so that 1.10 stays 1.10. Zero has no sign.
        internal static bool TryWrite<TChar>(decimal value, Span<TChar> destination, out int written)
        {
            byte* memory = stackalloc byte[DecimalPrecision + 1];
            DecimalDigits digits = ReadDigits(value, memory);
            var text = new NumberText<TChar>(destination);
            if (decimal.IsNegative(value) && digits.Length != 0) text.Write('-');
            WriteFixed(ref text, digits, value.Scale);
            return text.End(out written);
        }

        internal static bool TryFormat<TChar>(decimal value, ReadOnlySpan<char> format, Span<TChar> destination, out int written)
        {
            var kind = ReadFormat(format, out var precision);
            var upper = (char)(kind & ~0x20);
            if (upper == 'G' && precision < 0) return TryWrite(value, destination, out written);
            if (upper != 'F' && upper != 'E' && upper != 'G') TrapRuntime.Trap();
            byte* memory = stackalloc byte[DecimalPrecision + 1];
            DecimalDigits digits = ReadDigits(value, memory);
            if (precision < 0) precision = upper == 'F' ? 2 : 6;
            else if (upper == 'G' && precision == 0) precision = digits.Length;
            digits.Round(upper == 'F' ? digits.Point + precision : upper == 'E' ? precision + 1 : precision);
            var text = new NumberText<TChar>(destination);
            if (decimal.IsNegative(value) && digits.Length != 0) text.Write('-');
            if (upper == 'F') WriteFixed(ref text, digits, precision);
            else if (upper == 'E') WriteScientific(ref text, digits, precision, kind, 3);
            else WriteGeneral(ref text, digits, precision, (char)(kind & 0x20 | 'E'));
            return text.End(out written);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool TryParse<TChar>(ReadOnlySpan<TChar> text, NumberStyles style, out decimal result)
        {
            if ((style & ~(NumberStyles.Number | NumberStyles.AllowExponent)) != 0) TrapRuntime.Trap();
            result = default;
            int index = 0;
            if ((style & NumberStyles.AllowLeadingWhite) != 0) SkipWhite(text, ref index);
            bool negative = false;
            bool signed = (style & NumberStyles.AllowLeadingSign) != 0 && At(text, index) is '-' or '+';
            if (signed) negative = At(text, index++) == '-';

            byte* memory = stackalloc byte[DecimalTextDigits + 1];
            var digits = new DecimalDigits(memory, DecimalTextDigits);
            if (!TryReadDigits(text, style, ref index, ref digits)) return false;
            if ((style & NumberStyles.AllowExponent) != 0) digits.Point += ReadExponent(text, ref index);
            for (; ; index++)
            {
                int character = At(text, index);
                if ((style & NumberStyles.AllowTrailingWhite) != 0 && IsWhite(character)) continue;
                if ((style & NumberStyles.AllowTrailingSign) == 0 || signed || character is not ('-' or '+')) break;
                signed = true;
                negative = character == '-';
            }
            while (At(text, index) == 0) index++;
            return index == text.Length && TryToDecimal(digits, memory, negative, ref result);
        }

        private static bool TryToDecimal(in DecimalDigits digits, byte* memory, bool negative, ref decimal result)
        {
            memory[digits.Length] = 0;
            var number = new NumberBuffer { DigitsPtr = memory, DigitsCount = digits.Length, Scale = digits.Point, IsNegative = negative };
            return TryNumberToDecimal(ref number, ref result);
        }

        // The nearest decimal, from all digits of the number. What is too small for one is a zero without a sign or a scale.
        internal static decimal ToDecimal(in FloatingParts value)
        {
            byte* memory = stackalloc byte[MostDigits + 1];
            var digits = new DecimalDigits(memory, MostDigits);
            digits.Read(value, MostDigits, afterPoint: false);
            decimal result = default;
            if (!value.IsFinite || !TryToDecimal(digits, memory, value.IsNegative, ref result)) TrapRuntime.Trap();
            return result == 0m ? default : result;
        }

        internal static double ToDouble(decimal value)
        {
            byte* memory = stackalloc byte[DecimalPrecision + 1];
            double magnitude = BitConverter.UInt64BitsToDouble(ReadDigits(value, memory).ToFloating(52, 0x7FF));
            return decimal.IsNegative(value) ? -magnitude : magnitude;
        }

        internal static float ToSingle(decimal value)
        {
            byte* memory = stackalloc byte[DecimalPrecision + 1];
            float magnitude = BitConverter.UInt32BitsToSingle((uint)ReadDigits(value, memory).ToFloating(23, 0xFF));
            return decimal.IsNegative(value) ? -magnitude : magnitude;
        }
    }
}

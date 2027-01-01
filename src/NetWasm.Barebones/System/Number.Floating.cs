// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System
{
    // The text of a double and a float, as UTF-16 or UTF-8.
    internal static unsafe partial class Number
    {
        private const int MostShortestDigits = 17;

        // The middle of two numbers has up to 768 digits, and one more says whether a text goes on after them.
        private const int MostDigits = 769;

        internal static bool TryWriteFloating<TChar>(double value, Span<TChar> destination, out int written)
        {
            byte* digits = stackalloc byte[MostShortestDigits + 1];
            return TryWriteFloating(new FloatingParts(value), new DecimalDigits(digits, MostShortestDigits), MostShortestDigits, destination, out written);
        }

        internal static bool TryWriteFloating<TChar>(float value, Span<TChar> destination, out int written)
        {
            byte* digits = stackalloc byte[MostShortestDigits + 1];
            return TryWriteFloating(new FloatingParts(value), new DecimalDigits(digits, MostShortestDigits), 9, destination, out written);
        }

        internal static bool TryFormatFloating<TChar>(double value, ReadOnlySpan<char> format, Span<TChar> destination, out int written)
        {
            byte* digits = stackalloc byte[MostDigits + 1];
            return TryFormatFloating(new FloatingParts(value), new DecimalDigits(digits, MostDigits), 17, format, destination, out written);
        }

        internal static bool TryFormatFloating<TChar>(float value, ReadOnlySpan<char> format, Span<TChar> destination, out int written)
        {
            byte* digits = stackalloc byte[MostDigits + 1];
            return TryFormatFloating(new FloatingParts(value), new DecimalDigits(digits, MostDigits), 9, format, destination, out written);
        }

        // The fewest digits that no other number of the type has. `roundTrip` is how many of them any number of the type needs at most.
        private static bool TryWriteFloating<TChar>(in FloatingParts value, DecimalDigits digits, int roundTrip, Span<TChar> destination,
            out int written)
        {
            var text = new NumberText<TChar>(destination);
            if (!value.IsFinite) return WriteSymbol(value, destination, out written);
            if (value.IsNegative) text.Write('-');
            digits.Read(value, DecimalDigits.Shortest, afterPoint: false);
            WriteGeneral(ref text, digits, roundTrip, 'E');
            return text.End(out written);
        }

        private static bool TryFormatFloating<TChar>(in FloatingParts value, DecimalDigits digits, int roundTrip, ReadOnlySpan<char> format,
            Span<TChar> destination, out int written)
        {
            if (!value.IsFinite) return WriteSymbol(value, destination, out written);
            var kind = ReadFormat(format, out var precision);
            var upper = (char)(kind & ~0x20);
            var text = new NumberText<TChar>(destination);
            if (value.IsNegative) text.Write('-');
            if (upper != 'F' && upper != 'E' && upper != 'G' && upper != 'R') TrapRuntime.Trap();
            if (precision < 0) precision = upper == 'F' ? 2 : upper == 'E' ? 6 : 0;
            bool shortest = upper == 'R' || upper == 'G' && precision == 0;
            digits.Read(value, shortest ? DecimalDigits.Shortest : upper == 'E' ? precision + 1 : precision, afterPoint: upper == 'F');
            if (upper == 'F') WriteFixed(ref text, digits, precision);
            else if (upper == 'E') WriteScientific(ref text, digits, precision, kind, 3);
            else WriteGeneral(ref text, digits, shortest ? roundTrip : precision, (char)(kind & 0x20 | 'E'));
            return text.End(out written);
        }

        private static bool WriteSymbol<TChar>(in FloatingParts value, Span<TChar> destination, out int written) =>
            ValueText.TryWriteText(value.IsNan ? "NaN" : value.IsNegative ? "-Infinity" : "Infinity", destination, out written);

        // Without an exponent as long as that takes no more digits than the number may have.
        private static void WriteGeneral<TChar>(ref NumberText<TChar> text, DecimalDigits digits, int most, char exponent)
        {
            if (digits.Point > most || digits.Point < -3) WriteScientific(ref text, digits, Math.Max(digits.Length, 1) - 1, exponent, 2);
            else WriteFixed(ref text, digits, Math.Max(digits.Length - digits.Point, 0));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WriteFixed<TChar>(ref NumberText<TChar> text, DecimalDigits digits, int afterPoint)
        {
            for (int place = Math.Min(1 - digits.Point, 0); place <= afterPoint && text.Fits; place++)
            {
                if (place == 1) text.Write('.');
                text.Write(digits.At(digits.Point + place - 1));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WriteScientific<TChar>(ref NumberText<TChar> text, DecimalDigits digits, int afterPoint, char exponent,
            int exponentDigits)
        {
            for (int index = 0; index <= afterPoint && text.Fits; index++)
            {
                if (index == 1) text.Write('.');
                text.Write(digits.At(index));
            }
            text.Write(exponent);
            int power = digits.Length == 0 ? 0 : digits.Point - 1;
            text.Write(power < 0 ? '-' : '+');
            power = Math.Abs(power);
            for (int divisor = exponentDigits == 2 && power < 100 ? 10 : 100; divisor != 0; divisor /= 10)
            {
                text.Write('0' + power / divisor % 10);
            }
        }
    }
}

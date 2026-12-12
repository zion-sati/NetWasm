// Portions of this invariant-only numeric implementation are adapted from
// dotnet/runtime System.Private.CoreLib Number.Parsing.cs and
// Number.Formatting.cs. The upstream implementation is licensed under MIT.
// Copyright (c) .NET Foundation and Contributors.
//
// Integer formatting is ported separately in Number.IntegerFormatting.cs.
// The remaining parsing and floating-point support here uses invariant culture.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace System
{
    internal static partial class Number
    {
        // ToString() with no format: the shortest round-trip form, without the
        // format string machinery.
        internal static string FormatSingle(float value) =>
            FormatShortestFloating<float>(BitConverter.SingleToUInt32Bits(value));

        internal static string FormatDouble(double value) =>
            FormatShortestFloating<double>(BitConverter.DoubleToUInt64Bits(value));

        internal static string FormatShortestFloating<TNumber>(ulong bits, NumberFormatInfo? info = null)
            where TNumber : unmanaged, IBinaryFloatParseAndFormatInfo<TNumber>
        {
            // The longest result with the invariant symbols, "-2.2250738585072014E-308", is 24 characters; other
            // symbols grow the builder.
            var builder = new ValueStringBuilder(stackalloc char[32]);
            AppendShortestFloating<TNumber>(ref builder, bits, info);
            return builder.ToString();
        }

        // The shortest digits that round-trip, as ToString() writes them, with the
        // provider's symbols, or the current culture's without one. It takes no
        // format string, so a program that never passes one does not reach the
        // custom format parser and formatter.
        internal static void AppendShortestFloating<TNumber>(scoped ref ValueStringBuilder builder, ulong bits, NumberFormatInfo? info = null)
            where TNumber : unmanaged, IBinaryFloatParseAndFormatInfo<TNumber> =>
            AppendRoundTripFloating<TNumber>(ref builder, bits, TNumber.MaxRoundTripDigits, lowerExponent: false, info);

        // The fewest digits, up to maxDigits, that convert back to the same value.
        private static unsafe void AppendRoundTripFloating<TNumber>(
            scoped ref ValueStringBuilder builder,
            ulong bits,
            int maxDigits,
            bool lowerExponent,
            NumberFormatInfo? info)
            where TNumber : unmanaged, IBinaryFloatParseAndFormatInfo<TNumber>
        {
            var fractionBits = TNumber.NormalMantissaBits - 1;
            var exponentBits = TNumber.ExponentBits;
            var exponentMask = (1UL << exponentBits) - 1;
            var exponent = (bits >> fractionBits) & exponentMask;
            var fraction = bits & ((1UL << fractionBits) - 1);
            if (exponent == exponentMask)
            {
                builder.Append(fraction != 0 ? info?.NaNSymbol ?? NumberFormatInfo.CurrentNaNSymbol :
                    (bits >> (fractionBits + exponentBits)) != 0
                        ? info?.NegativeInfinitySymbol ?? NumberFormatInfo.CurrentNegativeInfinitySymbol
                        : info?.PositiveInfinitySymbol ?? NumberFormatInfo.CurrentPositiveInfinitySymbol);
                return;
            }
            var negative = (bits >> (fractionBits + exponentBits)) != 0;
            if (exponent == 0 && fraction == 0)
            {
                if (negative) builder.Append(info is null ? NumberFormatInfo.CurrentNegativeSignTChar<char>() : info.NegativeSignTChar<char>());
                builder.Append('0');
                return;
            }

            // The shortest digits that round-trip, from upstream's Grisu3 with its Dragon4 fallback, as desktop
            // computes them; a stack buffer holds them, so ToString allocates only its string.
            byte* pDigits = stackalloc byte[TNumber.NumberBufferLength];
            var number = new NumberBuffer(NumberBufferKind.FloatingPoint, pDigits, TNumber.NumberBufferLength);
            var value = TNumber.BitsToFloat(bits);
            if (!Grisu3.TryRun(value, -1, ref number))
            {
                Dragon4(value, -1, isSignificantDigits: true, ref number);
            }
            Span<char> selected = stackalloc char[number.DigitsCount];
            for (var index = 0; index < number.DigitsCount; index++)
            {
                selected[index] = (char)number.Digits[index];
            }
            var selectedLength = number.DigitsCount;
            var decimalExponent = number.Scale - 1;
            AppendGeneralDigits(
                ref builder,
                selected,
                selectedLength,
                decimalExponent,
                negative,
                maxDigits,
                lowerExponent,
                info is null ? NumberFormatInfo.CurrentNegativeSignTChar<char>() : info.NegativeSignTChar<char>(),
                info is null ? NumberFormatInfo.CurrentNumberDecimalSeparatorTChar<char>() : info.NumberDecimalSeparatorTChar<char>(),
                info is null ? NumberFormatInfo.CurrentPositiveSignTChar<char>() : info.PositiveSignTChar<char>());
        }

        private static void AppendGeneralDigits(
            scoped ref ValueStringBuilder builder,
            scoped ReadOnlySpan<char> digits,
            int digitCount,
            int decimalExponent,
            bool negative,
            int maxRoundTripDigits,
            bool lowerExponent,
            ReadOnlySpan<char> negativeSign,
            ReadOnlySpan<char> decimalSeparator,
            ReadOnlySpan<char> positiveSign)
        {
            var scientific = decimalExponent < -4 || decimalExponent >= maxRoundTripDigits;
            if (!scientific)
            {
                if (negative) builder.Append(negativeSign);
                if (decimalExponent >= 0)
                {
                    var wholeDigits = decimalExponent + 1;
                    if (wholeDigits >= digitCount)
                    {
                        builder.Append(digits.Slice(0, digitCount));
                        builder.Append('0', wholeDigits - digitCount);
                        return;
                    }
                    builder.Append(digits.Slice(0, wholeDigits));
                    builder.Append(decimalSeparator);
                    builder.Append(digits.Slice(wholeDigits, digitCount - wholeDigits));
                    return;
                }
                var zeros = -decimalExponent - 1;
                builder.Append('0');
                builder.Append(decimalSeparator);
                builder.Append('0', zeros);
                builder.Append(digits.Slice(0, digitCount));
                return;
            }

            var absoluteExponent = decimalExponent < 0 ? -decimalExponent : decimalExponent;
            var exponentDigits = absoluteExponent >= 100 ? 3 : 2;
            if (negative) builder.Append(negativeSign);
            builder.Append(digits[0]);
            if (digitCount > 1)
            {
                builder.Append(decimalSeparator);
                builder.Append(digits.Slice(1, digitCount - 1));
            }
            builder.Append(lowerExponent ? 'e' : 'E');
            builder.Append(decimalExponent < 0 ? negativeSign : positiveSign);
            Span<char> exponentBuffer = stackalloc char[10];
            var position = exponentBuffer.Length;
            for (var index = exponentDigits - 1; index >= 0; index--)
            {
                exponentBuffer[--position] = (char)('0' + absoluteExponent % 10);
                absoluteExponent /= 10;
            }
            builder.Append(exponentBuffer[position..]);
        }

        private static bool IsAsciiWhiteSpace(char value) =>
            value is ' ' or '\t' or '\r' or '\n' or '\f' or '\v';

        internal static int Compare(long left, long right) => left < right ? -1 : left > right ? 1 : 0;
        internal static int Compare(ulong left, ulong right) => left < right ? -1 : left > right ? 1 : 0;

    }
}

// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
//
// Ported verbatim from dotnet/runtime v11.0.0 (deae2e32bf0e018e09d64597b7c59b62b73bb3ce),
// src/libraries/System.Private.CoreLib/src/System/Decimal.DecCalc.cs.
// NetWasm deviation: the conversions from and to floating-point numbers, which need UInt128, and the table that is an array are apart, so
// that a library without those can share the rest.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using X86 = System.Runtime.Intrinsics.X86;

#pragma warning disable SYSLIB5004 // DivRem is marked as [Experimental], see https://github.com/dotnet/runtime/issues/82194

namespace System
{
    public partial struct Decimal
    {
        private partial struct DecCalc
        {
            /// <summary>
            /// Convert float to Decimal
            /// </summary>
            internal static void VarDecFromR4(float input, out DecCalc result)
            {
                VarDecFromFloat(input, out result);
            }

            /// <summary>
            /// Convert double to Decimal
            /// </summary>
            internal static void VarDecFromR8(double input, out DecCalc result)
            {
                VarDecFromFloat(input, out result);
            }

            /// <summary>
            /// Convert a binary floating-point value to Decimal.
            /// </summary>
            /// <remarks>
            /// The exact value of the floating-point input is correctly rounded to the nearest Decimal, so
            /// <c>(decimal)value</c> matches <c>decimal.Parse(value.ToString("G99"))</c>. The value is
            /// <c>significand * 2^exponent</c>; for <c>exponent &lt; 0</c> that equals
            /// <c>(significand * 5^-exponent) * 10^exponent</c>, an exact base-10 fraction that is rounded once
            /// to fit within a Decimal's 96-bit mantissa and scale. Prior implementations incorrectly assumed
            /// the source only had 15 (double) or 7 (float) digits of precision, which truncated otherwise
            /// representable digits (e.g. <c>(decimal)1.23</c> gave <c>1.23</c> instead of
            /// <c>1.2299999999999999822364316060</c>).
            /// </remarks>
            private static void VarDecFromFloat<TNumber>(TNumber input, out DecCalc result)
                where TNumber : unmanaged, IBinaryFloatParseAndFormatInfo<TNumber>
            {
                if (TNumber.IsZero(input))
                {
                    // Preserves the historical behavior where negative zero maps to positive Decimal zero.
                    result = default;
                    return;
                }

                if (!TNumber.IsFinite(input))
                    Number.ThrowDecimalOverflowException();

                bool isNegative = TNumber.IsNegative(input);
                TNumber value = isNegative ? -input : input;

                // Decompose the magnitude into an odd significand and a binary exponent such that
                // value == significand * 2^exponent. Forcing the significand odd makes -exponent equal to the
                // exact number of base-10 fractional digits when exponent is negative, since
                // value == significand * 5^-exponent * 10^exponent and 5^-exponent is odd.
                int denormalMantissaBits = TNumber.DenormalMantissaBits;
                ulong bits = TNumber.FloatToBits(value);
                ulong significand = bits & TNumber.DenormalMantissaMask;
                int biasedExponent = (int)((bits >> denormalMantissaBits) & (((ulong)1 << TNumber.ExponentBits) - 1));

                int exponent;
                if (biasedExponent == 0)
                {
                    exponent = 1 - TNumber.ExponentBias - denormalMantissaBits;
                }
                else
                {
                    significand |= 1UL << denormalMantissaBits;
                    exponent = biasedExponent - TNumber.ExponentBias - denormalMantissaBits;
                }

                int trailingZeros = BitOperations.TrailingZeroCount(significand);
                significand >>= trailingZeros;
                exponent += trailingZeros;

                UInt128 mantissa;
                int scale;

                if (exponent >= 0)
                {
                    // value == significand * 2^exponent is an exact integer. It occupies
                    // (significandBits + exponent) bits, so it fits in a Decimal's 96-bit mantissa exactly when
                    // that sum is at most 96. Checking the bit count up front also avoids shifting past the
                    // UInt128 width, which would silently truncate the high bits and mask the overflow.
                    int significandBits = 64 - BitOperations.LeadingZeroCount(significand);
                    if ((significandBits + exponent) > 96)
                        Number.ThrowDecimalOverflowException();

                    mantissa = (UInt128)significand << exponent;
                    scale = 0;
                }
                else
                {
                    // value == (significand * 5^k) * 10^-k has exactly k fractional digits. Decimal supports at
                    // most DEC_SCALE_MAX fractional digits and a 96-bit mantissa, so round the exact value to the
                    // largest scale that still fits, using a single correct (round-to-nearest-even) rounding.
                    int k = -exponent;
                    scale = Math.Min(k, DEC_SCALE_MAX);

                    while (true)
                    {
                        // significand < 2^53 and 5^scale <= 5^28 < 2^66, so the product is < 2^119.
                        UInt128 numerator = (UInt128)significand * Pow5(scale);
                        mantissa = RoundShiftRightEven(numerator, k - scale);

                        if ((mantissa >> 96) == UInt128.Zero)
                            break;

                        // The rounded value needs more than 96 bits; drop another base-10 digit and round again
                        // from the exact numerator (never from the already-rounded value) to avoid double rounding.
                        scale--;
                    }
                }

                result = default;

                if (mantissa == UInt128.Zero)
                {
                    // A tiny magnitude rounded to zero. Leave the canonical zero (positive, scale 0) that
                    // 'result = default' already produced rather than stamping a sign or scale, matching the
                    // historical underflow behavior and avoiding a non-canonical signed or scaled zero.
                    return;
                }

                result.uflags = (isNegative ? SignMask : 0) | ((uint)scale << ScaleShift);
                result.Low64 = (ulong)mantissa;
                result.High = (uint)(mantissa >> 64);
            }

            /// <summary>
            /// Convert Decimal to float
            /// </summary>
            internal static float VarR4FromDec(in decimal value)
            {
                float flt = DecimalToFloatingPoint<float>(value.Low64, value.High, value.Scale);
                return decimal.IsNegative(value) ? -flt : flt;
            }

            /// <summary>
            /// Convert Decimal to double
            /// </summary>
            internal static double VarR8FromDec(in decimal value)
            {
                double dbl = DecimalToFloatingPoint<double>(value.Low64, value.High, value.Scale);
                return decimal.IsNegative(value) ? -dbl : dbl;
            }

            internal static Half VarHalfFromDec(in decimal value)
            {
                Half result = DecimalToFloatingPoint<Half>(value.Low64, value.High, value.Scale);
                return decimal.IsNegative(value) ? -result : result;
            }

            internal static BFloat16 VarBFloat16FromDec(in decimal value)
            {
                BFloat16 result = DecimalToFloatingPoint<BFloat16>(value.Low64, value.High, value.Scale);
                return decimal.IsNegative(value) ? -result : result;
            }

            /// <summary>
            /// Correctly round the magnitude of a Decimal (mantissa is (<paramref name="high"/>,
            /// <paramref name="low64"/>) and the value is <c>mantissa / 10^<paramref name="scale"/></c>) to the
            /// nearest <typeparamref name="TFloat"/>.
            /// </summary>
            /// <remarks>
            /// When the mantissa fits in 64 bits this reuses the correctly-rounded fast paths from the
            /// floating-point parser (Clinger's exact-arithmetic path and the Eisel-Lemire path in
            /// <see cref="Number.ComputeFloat{TFloat}(long, ulong)"/>), which avoid the integer division that
            /// dominates the general case. Everything else - a mantissa wider than 64 bits, or the rare input
            /// the Eisel-Lemire path cannot decide - falls back to <see cref="DecimalToFloatingPointExact"/>,
            /// which is always correctly rounded.
            /// </remarks>
            private static TFloat DecimalToFloatingPoint<TFloat>(ulong low64, uint high, int scale)
                where TFloat : unmanaged, IBinaryFloatParseAndFormatInfo<TFloat>
            {
                if ((low64 | high) == 0)
                    return TFloat.Zero;

                if (high == 0)
                {
                    // The mantissa fits in 64 bits, so the value is exactly low64 * 10^-scale.

                    // Clinger's fast path: when both the mantissa and 10^scale are exactly representable, a
                    // single floating-point divide is guaranteed to be correctly rounded.
                    if ((low64 <= TFloat.MaxMantissaFastPath) && (scale <= TFloat.MaxExponentFastPath))
                    {
                        return TFloat.CreateSaturating((double)low64 / Number.Pow10DoubleTable[scale]);
                    }

                    // Eisel-Lemire: a division-free correctly-rounded approximation that succeeds for all but a
                    // rare set of inputs, which it signals with a non-positive exponent so they fall through to
                    // the exact path below. Its tie-to-even correction only covers exponents down to
                    // MinExponentRoundToEven.
                    if (-scale >= TFloat.MinExponentRoundToEven)
                    {
                        (int Exponent, ulong Mantissa) am = Number.ComputeFloat<TFloat>(-scale, low64);
                        if (am.Exponent > 0)
                        {
                            ulong bits = am.Mantissa | ((ulong)(uint)am.Exponent << TFloat.DenormalMantissaBits);
                            return TFloat.BitsToFloat(bits);
                        }
                    }
                }

                // Round directly to the target precision. The resulting value is exactly representable as a double,
                // so converting it to TFloat does not introduce another rounding step.
                return TFloat.CreateSaturating(
                    DecimalToFloatingPointExact(low64, high, scale, TFloat.MinBinaryExponent, TFloat.DenormalMantissaBits));
            }

            /// <summary>
            /// Correctly round a Decimal magnitude to a binary floating-point value with the specified format.
            /// </summary>
            /// <remarks>
            /// Subnormal values are rounded to the format's fixed subnormal spacing. Normal values are rounded to
            /// its significand precision. The value is <c>mantissa / 10^scale = round(mantissa / 5^scale) * 2^-scale</c>;
            /// the power of two is exact for the Decimal range, so a single 128-bit division can provide the rounding
            /// bits and sticky bit needed for round-to-nearest-even.
            /// </remarks>
            private static double DecimalToFloatingPointExact(ulong low64, uint high, int scale, int minBinaryExponent, int denormalMantissaBits)
            {
                UInt128 mantissa = new UInt128(high, low64);
                Debug.Assert(mantissa != UInt128.Zero);

                UInt128 divisor = Pow5(scale);

                int mantissaBits = 128 - (int)UInt128.LeadingZeroCount(mantissa);
                int divisorBits = 128 - (int)UInt128.LeadingZeroCount(divisor);
                int minNormalShift = scale + minBinaryExponent;

                // Compare against the minimum normal value without shifting beyond UInt128.
                bool isSubnormal;
                if (minNormalShift >= 0)
                {
                    int minNormalBits = divisorBits + minNormalShift;
                    isSubnormal = minNormalBits > mantissaBits;
                    if (minNormalBits == mantissaBits)
                    {
                        isSubnormal = mantissa < (divisor << minNormalShift);
                    }
                }
                else
                {
                    int scaledMantissaBits = mantissaBits - minNormalShift;
                    isSubnormal = scaledMantissaBits < divisorBits;
                    if (scaledMantissaBits == divisorBits)
                    {
                        isSubnormal = (mantissa << -minNormalShift) < divisor;
                    }
                }

                if (isSubnormal)
                {
                    // Subnormals are integer multiples of 2^(minBinaryExponent - denormalMantissaBits).
                    int subnormalExponent = minBinaryExponent - denormalMantissaBits;
                    int subnormalShift = -scale - subnormalExponent;

                    UInt128 subnormalNumerator, subnormalDenominator;
                    if (subnormalShift >= 0)
                    {
                        Debug.Assert(mantissaBits + subnormalShift <= 128);
                        subnormalNumerator = mantissa << subnormalShift;
                        subnormalDenominator = divisor;
                    }
                    else
                    {
                        Debug.Assert(divisorBits - subnormalShift <= 128);
                        subnormalNumerator = mantissa;
                        subnormalDenominator = divisor << -subnormalShift;
                    }

                    (UInt128 subnormalQuotient, UInt128 subnormalRemainder) = UInt128.DivRem(subnormalNumerator, subnormalDenominator);
                    UInt128 twiceSubnormalRemainder = subnormalRemainder << 1;
                    if ((twiceSubnormalRemainder > subnormalDenominator) ||
                        ((twiceSubnormalRemainder == subnormalDenominator) && ((subnormalQuotient & UInt128.One) != UInt128.Zero)))
                    {
                        subnormalQuotient++;
                    }

                    return Math.ScaleB((double)(ulong)subnormalQuotient, subnormalExponent);
                }

                // Scale the operands so the quotient has two extra bits for rounding, on top of the significand.
                // The shifted operands are provably within 128 bits.
                int significandBits = denormalMantissaBits + 1;
                int shift = (significandBits + 1) - (mantissaBits - divisorBits);

                UInt128 numerator, denominator;
                if (shift >= 0)
                {
                    numerator = mantissa << shift;
                    denominator = divisor;
                }
                else
                {
                    numerator = mantissa;
                    denominator = divisor << -shift;
                }

                (UInt128 quotient, UInt128 remainder) = UInt128.DivRem(numerator, denominator);

                // The quotient has either (significandBits + 1) or (significandBits + 2) bits.
                int quotientBits = 128 - (int)UInt128.LeadingZeroCount(quotient);
                int drop = quotientBits - significandBits;
                Debug.Assert(drop is 1 or 2, "The scaling above guarantees one guard bit and at most one extra bit, so the ulong shifts and masks below stay in range.");

                ulong keep = (ulong)(quotient >> drop);
                ulong roundBits = (ulong)(quotient & ((UInt128.One << drop) - 1));
                ulong half = 1UL << (drop - 1);
                bool sticky = (remainder != UInt128.Zero) || ((roundBits & (half - 1)) != 0);

                bool roundUp;
                if (roundBits > half)
                    roundUp = true;
                else if (roundBits < half)
                    roundUp = false;
                else
                    roundUp = sticky || ((keep & 1) != 0); // exactly halfway: round to even

                if (roundUp && (++keep == (1UL << significandBits)))
                {
                    // The increment carried out of the significand; drop the now-redundant low bit and account
                    // for it in the exponent instead.
                    keep >>= 1;
                    drop++;
                }

                int exponent = drop - shift - scale;
                return Math.ScaleB((double)keep, exponent);
            }

            /// <summary>
            /// 5 raised to <paramref name="exponent"/> as a <see cref="UInt128"/>, for <c>0 &lt;= exponent &lt;= DEC_SCALE_MAX</c>.
            /// </summary>
            private static UInt128 Pow5(int exponent)
            {
                Debug.Assert((uint)exponent <= DEC_SCALE_MAX);

                // Only 5^28 (the maximum Decimal scale) does not fit in a single ulong.
                ReadOnlySpan<ulong> pow5 =
                [
                    1, 5, 25, 125, 625, 3125, 15625, 78125, 390625, 1953125,
                    9765625, 48828125, 244140625, 1220703125, 6103515625, 30517578125,
                    152587890625, 762939453125, 3814697265625, 19073486328125,
                    95367431640625, 476837158203125, 2384185791015625, 11920928955078125,
                    59604644775390625, 298023223876953125, 1490116119384765625,
                    7450580596923828125, 359414837200037393
                ];
                return new UInt128((exponent == DEC_SCALE_MAX) ? 2u : 0u, pow5[exponent]);
            }

            /// <summary>
            /// Round <paramref name="value"/> divided by <c>2^shift</c> to the nearest integer, with ties going
            /// to the even result.
            /// </summary>
            private static UInt128 RoundShiftRightEven(UInt128 value, int shift)
            {
                if (shift <= 0)
                    return value;

                if (shift >= 128)
                {
                    // value < 2^128, so value / 2^shift < 1. It rounds to one only when shift == 128 and value is
                    // strictly greater than one half (2^127); every other case rounds to zero.
                    if ((shift == 128) && (value > (UInt128.One << 127)))
                        return UInt128.One;
                    return UInt128.Zero;
                }

                UInt128 quotient = value >> shift;
                UInt128 remainder = value & ((UInt128.One << shift) - UInt128.One);
                UInt128 half = UInt128.One << (shift - 1);

                if ((remainder > half) || ((remainder == half) && ((quotient & UInt128.One) != UInt128.Zero)))
                    quotient++;

                return quotient;
            }

            private static readonly PowerOvfl[] PowerOvflValues =
            [
                // This is a table of the largest values that can be in the upper two
                // uints of a 96-bit number that will not overflow when multiplied
                // by a given power.  For the upper word, this is a table of
                // 2^32 / 10^n for 1 <= n <= 8.  For the lower word, this is the
                // remaining fraction part * 2^32.  2^32 = 4294967296.
                //
                new PowerOvfl(429496729, 2576980377, 2576980377),  // 10^1 remainder 0.6
                new PowerOvfl(42949672,  4123168604, 687194767),   // 10^2 remainder 0.16
                new PowerOvfl(4294967,   1271310319, 2645699854),  // 10^3 remainder 0.616
                new PowerOvfl(429496,    3133608139, 694066715),   // 10^4 remainder 0.1616
                new PowerOvfl(42949,     2890341191, 2216890319),  // 10^5 remainder 0.51616
                new PowerOvfl(4294,      4154504685, 2369172679),  // 10^6 remainder 0.551616
                new PowerOvfl(429,       2133437386, 4102387834),  // 10^7 remainder 0.9551616
                new PowerOvfl(42,        4078814305, 410238783),   // 10^8 remainder 0.09991616
            ];
        }
    }
}

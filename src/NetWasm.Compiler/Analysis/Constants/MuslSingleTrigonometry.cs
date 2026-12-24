// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0
//
// Portions: a managed port of musl's sinf.c, cosf.c, tanf.c, __sindf.c, __cosdf.c, __tandf.c and __rem_pio2f.c, as
// Emscripten 6.0.7 (the runtime's C library) carries them; musl's are FreeBSD msun's s_sinf.c, s_cosf.c, s_tanf.c,
// k_sinf.c, k_cosf.c, k_tanf.c and e_rem_pio2f.c. musl is MIT-licensed; the msun files carry these notices:
/*
 * Conversion to float by Ian Lance Taylor, Cygnus Support, ian@cygnus.com.
 * Optimized by Bruce D. Evans.
 */
/*
 * ====================================================
 * Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.
 *
 * Developed at SunPro, a Sun Microsystems, Inc. business.
 * Permission to use, copy, modify, and distribute this
 * software is freely granted, provided that this notice
 * is preserved.
 * ====================================================
 */
/*
 * ====================================================
 * Copyright 2004 Sun Microsystems, Inc.  All Rights Reserved.
 *
 * Permission to use, copy, modify, and distribute this
 * software is freely granted, provided that this notice
 * is preserved.
 * ====================================================
 */

using System;

namespace NetWasm.Compiler.Analysis.Constants;

// musl's sinf, cosf and tanf, which the runtime calls for MathF.Sin, Cos and Tan, for every finite float below
// LargeReductionBits in magnitude: the arguments __rem_pio2f reduces with its medium-size method. Each line follows
// musl's, computing in double (double_t is double on WebAssembly) with the same operations in the same order, which
// .NET evaluates in IEEE double as WebAssembly does, contracting none into a fused multiply-add. Left out, as no
// argument this takes reaches them: musl's returns for infinities and NaN, its __rem_pio2_large for larger arguments,
// and __rem_pio2f's two corrections of n, which only a directed rounding mode takes (its comment: "Matters with
// directed rounding"; none of the 486,539,264 floats from pi/4 to LargeReductionBits takes either in round to nearest,
// the only mode .NET and WebAssembly have, as MuslSingleTrigonometryTests checks). The C library's FORCE_EVALs only raise
// floating-point flags, which neither observes. Evaluate gives null for every other argument. MuslSingleTrigonometryTests
// also compares every argument this takes with what the runtime's own sinf, cosf, tanf and sincosf return, as
// eng/build-single-trigonometry-digests.mjs recorded it.
internal sealed class MuslSingleTrigonometry : ISingleTrigonometryEvaluator
{
    // |x|'s bits from which __rem_pio2f calls __rem_pio2_large: x ~>= 2^28*(pi/2).
    internal const uint LargeReductionBits = 0x4dc90fdb;

    // Small multiples of pi/2 rounded to double precision: musl's s1pio2 to s4pio2 (sinf.c), c1pio2 to c4pio2 (cosf.c)
    // and t1pio2 to t4pio2 (tanf.c), the same values.
    internal const double OnePio2 = 1.5707963267948966;   // 0x3FF921FB, 0x54442D18
    internal const double TwoPio2 = 3.141592653589793;    // 0x400921FB, 0x54442D18
    internal const double ThreePio2 = 4.71238898038469;   // 0x4012D97C, 0x7F3321D2
    internal const double FourPio2 = 6.283185307179586;   // 0x401921FB, 0x54442D18

    // __sindf.c: |sin(x)/x - s(x)| < 2**-37.5 (~[-4.89e-12, 4.824e-12]).
    internal const double S1 = -0.16666666641626524;      // -0x15555554cbac77.0p-55
    internal const double S2 = 0.008333329385889463;      //  0x111110896efbb2.0p-59
    internal const double S3 = -0.00019839334836096632;   // -0x1a00f9e2cae774.0p-65
    internal const double S4 = 2.718311493989822e-06;     //  0x16cd878c3b46a7.0p-71

    // __cosdf.c: |cos(x) - c(x)| < 2**-34.1 (~[-5.37e-11, 5.295e-11]).
    internal const double C0 = -0.499999997251031;        // -0x1ffffffd0c5e81.0p-54
    internal const double C1 = 0.04166662332373906;       //  0x155553e1053a42.0p-57
    internal const double C2 = -0.001388676377460993;     // -0x16c087e80f1e27.0p-62
    internal const double C3 = 2.439044879627741e-05;     //  0x199342e0ee5069.0p-68

    // __tandf.c: |tan(x)/x - t(x)| < 2**-25.5 (~[-2e-08, 2e-08]).
    internal const double T0 = 0.3333313950307914;        // 0x15554d3418c99f.0p-54
    internal const double T1 = 0.13339200271297674;       // 0x1112fd38999f72.0p-55
    internal const double T2 = 0.05338123784456704;       // 0x1b54c91d865afe.0p-57
    internal const double T3 = 0.024528318116654728;      // 0x191df3908c33ce.0p-58
    internal const double T4 = 0.002974357433599673;      // 0x185dadfcecf44e.0p-61
    internal const double T5 = 0.009465647849436732;      // 0x1362b9bf971bcd.0p-59

    // __rem_pio2f.c: toint = 1.5/EPS, invpio2 53 bits of 2/pi, pio2_1 the first 25 bits of pi/2, pio2_1t pi/2 - pio2_1.
    internal const double ToInt = 6755399441055744.0;     // 1.5/DBL_EPSILON
    internal const double InvPio2 = 0.6366197723675814;   // 0x3FE45F30, 0x6DC9C883
    internal const double Pio2_1 = 1.5707963109016418;    // 0x3FF921FB, 0x50000000
    internal const double Pio2_1t = 1.5893254773528196e-08; // 0x3E5110b4, 0x611A6263

    public float? Evaluate(SingleTrigonometricFunction function, float x)
    {
        if ((BitConverter.SingleToUInt32Bits(x) & 0x7fffffff) >= LargeReductionBits)
        {
            return null;
        }
        return function switch
        {
            SingleTrigonometricFunction.Sin => Sinf(x),
            SingleTrigonometricFunction.Cos => Cosf(x),
            SingleTrigonometricFunction.Tan => Tanf(x),
            _ => throw new ArgumentOutOfRangeException(nameof(function), function, "Not a trigonometric function."),
        };
    }

    private static float Sinf(float x)
    {
        var ix = BitConverter.SingleToUInt32Bits(x);
        var sign = ix >> 31 != 0;
        ix &= 0x7fffffff;

        if (ix <= 0x3f490fda) // |x| ~<= pi/4
        {
            if (ix < 0x39800000) // |x| < 2**-12
            {
                return x;
            }
            return Sindf(x);
        }
        if (ix <= 0x407b53d1) // |x| ~<= 5*pi/4
        {
            if (ix <= 0x4016cbe3) // |x| ~<= 3pi/4
            {
                return sign ? -Cosdf(x + OnePio2) : Cosdf(x - OnePio2);
            }
            return Sindf(sign ? -(x + TwoPio2) : -(x - TwoPio2));
        }
        if (ix <= 0x40e231d5) // |x| ~<= 9*pi/4
        {
            if (ix <= 0x40afeddf) // |x| ~<= 7*pi/4
            {
                return sign ? Cosdf(x + ThreePio2) : -Cosdf(x - ThreePio2);
            }
            return Sindf(sign ? x + FourPio2 : x - FourPio2);
        }

        // general argument reduction needed
        var n = RemPio2f(x, out var y);
        return (n & 3) switch
        {
            0 => Sindf(y),
            1 => Cosdf(y),
            2 => Sindf(-y),
            _ => -Cosdf(y),
        };
    }

    private static float Cosf(float x)
    {
        var ix = BitConverter.SingleToUInt32Bits(x);
        var sign = ix >> 31 != 0;
        ix &= 0x7fffffff;

        if (ix <= 0x3f490fda) // |x| ~<= pi/4
        {
            if (ix < 0x39800000) // |x| < 2**-12
            {
                return 1.0f;
            }
            return Cosdf(x);
        }
        if (ix <= 0x407b53d1) // |x| ~<= 5*pi/4
        {
            if (ix > 0x4016cbe3) // |x| ~> 3*pi/4
            {
                return -Cosdf(sign ? x + TwoPio2 : x - TwoPio2);
            }
            return sign ? Sindf(x + OnePio2) : Sindf(OnePio2 - x);
        }
        if (ix <= 0x40e231d5) // |x| ~<= 9*pi/4
        {
            if (ix > 0x40afeddf) // |x| ~> 7*pi/4
            {
                return Cosdf(sign ? x + FourPio2 : x - FourPio2);
            }
            return sign ? Sindf(-x - ThreePio2) : Sindf(x - ThreePio2);
        }

        // general argument reduction needed
        var n = RemPio2f(x, out var y);
        return (n & 3) switch
        {
            0 => Cosdf(y),
            1 => Sindf(-y),
            2 => -Cosdf(y),
            _ => Sindf(y),
        };
    }

    private static float Tanf(float x)
    {
        var ix = BitConverter.SingleToUInt32Bits(x);
        var sign = ix >> 31 != 0;
        ix &= 0x7fffffff;

        if (ix <= 0x3f490fda) // |x| ~<= pi/4
        {
            if (ix < 0x39800000) // |x| < 2**-12
            {
                return x;
            }
            return Tandf(x, odd: false);
        }
        if (ix <= 0x407b53d1) // |x| ~<= 5*pi/4
        {
            if (ix <= 0x4016cbe3) // |x| ~<= 3pi/4
            {
                return Tandf(sign ? x + OnePio2 : x - OnePio2, odd: true);
            }
            return Tandf(sign ? x + TwoPio2 : x - TwoPio2, odd: false);
        }
        if (ix <= 0x40e231d5) // |x| ~<= 9*pi/4
        {
            if (ix <= 0x40afeddf) // |x| ~<= 7*pi/4
            {
                return Tandf(sign ? x + ThreePio2 : x - ThreePio2, odd: true);
            }
            return Tandf(sign ? x + FourPio2 : x - FourPio2, odd: false);
        }

        // argument reduction
        var n = RemPio2f(x, out var y);
        return Tandf(y, (n & 1) != 0);
    }

    // __sindf.c
    private static float Sindf(double x)
    {
        // Try to optimize for parallel evaluation as in __tandf.c.
        var z = x * x;
        var w = z * z;
        var r = S3 + z * S4;
        var s = z * x;
        return (float)((x + s * (S1 + z * S2)) + s * w * r);
    }

    // __cosdf.c
    private static float Cosdf(double x)
    {
        // Try to optimize for parallel evaluation as in __tandf.c.
        var z = x * x;
        var w = z * z;
        var r = C2 + z * C3;
        return (float)(((1.0 + z * C0) + w * C1) + (w * z) * r);
    }

    // __tandf.c
    private static float Tandf(double x, bool odd)
    {
        var z = x * x;
        // Split up the polynomial into small independent terms to give opportunities for parallel evaluation (musl's
        // comment explains the order, which this keeps).
        var r = T4 + z * T5;
        var t = T2 + z * T3;
        var w = z * z;
        var s = z * x;
        var u = T0 + z * T1;
        r = (x + s * u) + (s * w) * (t + w * r);
        return (float)(odd ? -1.0 / r : r);
    }

    // __rem_pio2f.c's medium-size reduction (|x| ~< 2^28*(pi/2)): the remainder of x rem pi/2 in y, and n.
    internal static int RemPio2f(float x, out double y)
    {
        // Use a specialized rint() to get fn.
        var fn = (double)x * InvPio2 + ToInt - ToInt;
        var n = (int)fn;
        y = x - fn * Pio2_1 - fn * Pio2_1t;
        return n;
    }
}

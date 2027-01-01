// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;

namespace System.Runtime
{
    // The C library's math functions, as in NetWasm.CoreLib. nwc links those a program calls into its module.
    internal static unsafe class RuntimeImports
    {
        private const string Library = "NetWasm.Math";

        [DllImport(Library, EntryPoint = "acosf")]
        internal static extern float acosf(float x);

        [DllImport(Library, EntryPoint = "acosh")]
        internal static extern double acosh(double x);

        [DllImport(Library, EntryPoint = "asinf")]
        internal static extern float asinf(float x);

        [DllImport(Library, EntryPoint = "asinh")]
        internal static extern double asinh(double x);

        [DllImport(Library, EntryPoint = "asinhf")]
        internal static extern float asinhf(float x);

        [DllImport(Library, EntryPoint = "atan")]
        internal static extern double atan(double x);

        [DllImport(Library, EntryPoint = "atanf")]
        internal static extern float atanf(float x);

        [DllImport(Library, EntryPoint = "atan2")]
        internal static extern double atan2(double y, double x);

        [DllImport(Library, EntryPoint = "atan2f")]
        internal static extern float atan2f(float y, float x);

        [DllImport(Library, EntryPoint = "atanh")]
        internal static extern double atanh(double x);

        [DllImport(Library, EntryPoint = "atanhf")]
        internal static extern float atanhf(float x);

        [DllImport(Library, EntryPoint = "cbrt")]
        internal static extern double cbrt(double x);

        [DllImport(Library, EntryPoint = "ceil")]
        internal static extern double ceil(double x);

        [DllImport(Library, EntryPoint = "ceilf")]
        internal static extern float ceilf(float x);

        [DllImport(Library, EntryPoint = "cos")]
        internal static extern double cos(double x);

        [DllImport(Library, EntryPoint = "cosf")]
        internal static extern float cosf(float x);

        [DllImport(Library, EntryPoint = "cosh")]
        internal static extern double cosh(double x);

        [DllImport(Library, EntryPoint = "coshf")]
        internal static extern float coshf(float x);

        [DllImport(Library, EntryPoint = "exp")]
        internal static extern double exp(double x);

        [DllImport(Library, EntryPoint = "floor")]
        internal static extern double floor(double x);

        [DllImport(Library, EntryPoint = "floorf")]
        internal static extern float floorf(float x);

        [DllImport(Library, EntryPoint = "log")]
        internal static extern double log(double x);

        [DllImport(Library, EntryPoint = "log2")]
        internal static extern double log2(double x);

        [DllImport(Library, EntryPoint = "log10")]
        internal static extern double log10(double x);

        [DllImport(Library, EntryPoint = "log10f")]
        internal static extern float log10f(float x);

        [DllImport(Library, EntryPoint = "sin")]
        internal static extern double sin(double x);

        [DllImport(Library, EntryPoint = "sinf")]
        internal static extern float sinf(float x);

        [DllImport(Library, EntryPoint = "sinh")]
        internal static extern double sinh(double x);

        [DllImport(Library, EntryPoint = "sinhf")]
        internal static extern float sinhf(float x);

        [DllImport(Library, EntryPoint = "sqrt")]
        internal static extern double sqrt(double x);

        [DllImport(Library, EntryPoint = "sqrtf")]
        internal static extern float sqrtf(float x);

        [DllImport(Library, EntryPoint = "tan")]
        internal static extern double tan(double x);

        [DllImport(Library, EntryPoint = "tanf")]
        internal static extern float tanf(float x);

        [DllImport(Library, EntryPoint = "tanh")]
        internal static extern double tanh(double x);

        [DllImport(Library, EntryPoint = "tanhf")]
        internal static extern float tanhf(float x);

        [DllImport(Library, EntryPoint = "fma")]
        internal static extern double fma(double x, double y, double z);

        [DllImport(Library, EntryPoint = "sincos")]
        internal static extern void sincos(double x, double* sin, double* cos);

        [DllImport(Library, EntryPoint = "sincosf")]
        internal static extern void sincosf(float x, float* sin, float* cos);

        [DllImport(Library, EntryPoint = "fmaf")]
        internal static extern float fmaf(float x, float y, float z);

        [DllImport(Library, EntryPoint = "modf")]
        internal static extern double modf(double x, double* intptr);

        [DllImport(Library, EntryPoint = "modff")]
        internal static extern float modff(float x, float* intptr);
    }
}

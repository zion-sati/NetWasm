// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The operations NetWasmRelaxedSimd lets an engine choose a result for, and their neighbors that promise one result.
// Failures has a bit for each check whose result is outside what its .NET documentation allows; it is 0 on every engine.
// Choices has a bit for each place where the engine's result is the other allowed one, so it differs between engines and
// is 0 without relaxed SIMD.
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WebAssembly;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Wasm;

namespace RelaxedSimdFixture;

public static class Exports
{
    private static int s_failures;
    private static int s_choices;

    [WitExport("failures")]
    public static int Failures()
    {
        Run();
        return s_failures;
    }

    [WitExport("choices")]
    public static int Choices()
    {
        Run();
        return s_choices;
    }

    private static void Run()
    {
        s_failures = 0;
        s_choices = 0;
        MultiplyAddSingle(0);
        MultiplyAddDouble(1);
        MultiplyAddNumerics(2);
        ShuffleBytes(3);
        ShuffleWiderLanes(4);
        ConvertSigned(5);
        ConvertUnsigned(6);
        MinMaxSingle(7);
        MinMaxDouble(8);
        MinMaxIntegers(9);
        ClampNative(10);
        VectorOfT(11);
        ExactNeighbors(12);
        FusedMultiplyAddDouble(13);
        FusedMultiplyAddSingle(14);
        ClassSupport(15);
        DocumentedDotProduct(19);
        if (RelaxedSimd.IsSupported)
        {
            ClassFloatingPoint(16);
            ClassSelects(17);
            ClassIntegers(18);
        }
    }

    // Lanes 0 and 1: a * a loses its last bit unless the product and the sum round once. Lanes 2 and 3 round the same way
    // either way.
    private static void MultiplyAddSingle(int check)
    {
        const float A = 1f + 1f / 4096;
        var a = Opaque(Vector128.Create(A, -A, 3f, 0.5f));
        var b = Opaque(Vector128.Create(A, A, 4f, 8f));
        var c = Opaque(Vector128.Create(-(1f + 1f / 2048), 1f + 1f / 2048, 5f, -1f));
        const float Fused = 1f / (4096f * 4096f);

        var sum = Vector128.MultiplyAddEstimate(a, b, c);

        Either(check, sum[0] == 0f, sum[0] == Fused);
        Either(check, sum[1] == 0f, sum[1] == -Fused);
        Expect(check, sum[2] == 17f && sum[3] == 3f);
    }

    private static void MultiplyAddDouble(int check)
    {
        const double A = 1d + 1d / (1 << 27);
        var a = Opaque(Vector128.Create(A, 3d));
        var c = Opaque(Vector128.Create(-(1d + 1d / (1 << 26)), 5d));

        var sum = Vector128.MultiplyAddEstimate(a, Opaque(Vector128.Create(A, 4d)), c);

        Either(check, sum[0] == 0d, sum[0] == 1d / (1L << 54));
        Expect(check, sum[1] == 17d);
    }

    private static void MultiplyAddNumerics(int check)
    {
        var a = new Vector4(Opaque(Vector128.Create(2f, 3f, 4f, 5f)).AsVector4().X, 3f, 4f, 5f);
        Expect(check, Vector4.MultiplyAddEstimate(a, new Vector4(2f), Vector4.One) == new Vector4(5f, 7f, 9f, 11f));
        Expect(check, Vector4.Transform(a, Matrix4x4.CreateScale(2f)) == new Vector4(4f, 6f, 8f, 5f));
        Expect(check, Vector3.Transform(new Vector3(a.X, 3f, 4f), Matrix4x4.CreateTranslation(1f, 2f, 3f)) == new Vector3(3f, 5f, 7f));
    }

    // An index from 16 to 127 reads zero or the lane its low four bits name; one with its high bit set reads zero.
    private static void ShuffleBytes(int check)
    {
        var values = Opaque(Vector128.Create((byte)10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25));
        var indices = Opaque(Vector128.Create((byte)15, 0, 7, 8, 1, 14, 16, 31, 100, 127, 128, 200, 255, 3, 2, 143));

        var shuffled = Vector128.ShuffleNative(values, indices);

        for (var lane = 0; lane < 16; lane++)
        {
            int index = indices[lane];
            int value = shuffled[lane];
            if (index is < 16 or > 127)
            {
                Expect(check, value == (index < 16 ? 10 + index : 0));
            }
            else
            {
                Either(check, value == 0, value == 10 + (index & 15));
            }
        }
    }

    // A wider lane's index past the last lane reads zero or one of the lanes, whole.
    private static void ShuffleWiderLanes(int check)
    {
        var shorts = Vector128.ShuffleNative(Opaque(Vector128.Create((short)100, 101, 102, 103, 104, 105, 106, 107)),
            Opaque(Vector128.Create((short)7, 0, 3, 8, 9, 300, -1, 4)));
        Expect(check, shorts[0] == 107 && shorts[1] == 100 && shorts[2] == 103 && shorts[7] == 104);
        for (var lane = 3; lane < 7; lane++)
        {
            Either(check, shorts[lane] == 0, shorts[lane] is >= 100 and <= 107);
        }

        var ints = Vector128.ShuffleNative(Opaque(Vector128.Create(100, 101, 102, 103)), Opaque(Vector128.Create(3, 4, 0, -1)));
        Expect(check, ints[0] == 103 && ints[2] == 100);
        Either(check, ints[1] == 0, ints[1] is >= 100 and <= 103);
        Either(check, ints[3] == 0, ints[3] is >= 100 and <= 103);

        var longs = Vector128.ShuffleNative(Opaque(Vector128.Create(100L, 101L)), Opaque(Vector128.Create(1L, 0L)));
        Expect(check, longs[0] == 101 && longs[1] == 100);
        var past = Vector128.ShuffleNative(Opaque(Vector128.Create(100L, 101L)), Opaque(Vector128.Create(2L, -1L)));
        Either(check, past[0] == 0, past[0] is 100 or 101);
        Either(check, past[1] == 0, past[1] is 100 or 101);
    }

    // A value the integer type can hold converts exactly. For the others .NET and WebAssembly name no value: x64 engines
    // give 0x80000000 from the signed conversion, and Firefox gives the low bits of some from the unsigned one.
    private static void ConvertSigned(int check)
    {
        var exact = Vector128.ConvertToInt32Native(Opaque(Vector128.Create(-1.9f, 2.9f, -2147483648f, 2147483520f)));
        Expect(check, exact == Vector128.Create(-1, 2, int.MinValue, 2147483520));

        var outside = Vector128.ConvertToInt32Native(Opaque(Vector128.Create(float.NaN, 3e9f, -3e9f, float.PositiveInfinity)));
        Either(check, outside == Vector128.Create(0, int.MaxValue, int.MinValue, int.MaxValue), true);
    }

    private static void ConvertUnsigned(int check)
    {
        var exact = Vector128.ConvertToUInt32Native(Opaque(Vector128.Create(0f, 2.9f, 3e9f, 4294967040f)));
        Expect(check, exact == Vector128.Create(0u, 2u, 3000000000u, 4294967040u));

        var outside = Vector128.ConvertToUInt32Native(Opaque(Vector128.Create(float.NaN, 5e9f, -5f, float.NegativeInfinity)));
        Either(check, outside == Vector128.Create(0u, uint.MaxValue, 0u, 0u), true);
    }

    // With a NaN or two zeros of different sign, the result is either operand or, for a NaN, a NaN.
    private static void MinMaxSingle(int check)
    {
        var left = Opaque(Vector128.Create(float.NaN, 5f, 0f, -0f));
        var right = Opaque(Vector128.Create(5f, float.NaN, -0f, 0f));
        AllowedMinMax(check, Vector128.MinNative(left, right), left, right);
        AllowedMinMax(check, Vector128.MaxNative(left, right), left, right);

        var ordered = Opaque(Vector128.Create(1f, 7f, float.NegativeInfinity, -3f));
        var other = Opaque(Vector128.Create(2f, 6f, 0f, -4f));
        Expect(check, Vector128.MinNative(ordered, other) == Vector128.Create(1f, 6f, float.NegativeInfinity, -4f));
        Expect(check, Vector128.MaxNative(ordered, other) == Vector128.Create(2f, 7f, 0f, -3f));
    }

    private static void AllowedMinMax(int check, Vector128<float> result, Vector128<float> left, Vector128<float> right)
    {
        for (var lane = 0; lane < 4; lane++)
        {
            var bits = BitConverter.SingleToInt32Bits(result[lane]);
            // Without relaxed SIMD both methods give the right operand.
            var rightBits = BitConverter.SingleToInt32Bits(right[lane]);
            Either(check, bits == rightBits, bits == BitConverter.SingleToInt32Bits(left[lane])
                || (float.IsNaN(result[lane]) && (float.IsNaN(left[lane]) || float.IsNaN(right[lane]))));
        }
    }

    private static void MinMaxDouble(int check)
    {
        foreach (var (l, r) in new[] { (double.NaN, 5d), (5d, double.NaN), (0d, -0d), (-0d, 0d) })
        {
            var left = Opaque(Vector128.Create(l, 1d));
            var right = Opaque(Vector128.Create(r, 2d));
            var min = Vector128.MinNative(left, right);
            var max = Vector128.MaxNative(left, right);
            Expect(check, min[1] == 1d && max[1] == 2d);
            foreach (var result in new[] { min[0], max[0] })
            {
                var bits = BitConverter.DoubleToInt64Bits(result);
                Either(check, bits == BitConverter.DoubleToInt64Bits(r), bits == BitConverter.DoubleToInt64Bits(l)
                    || (double.IsNaN(result) && (double.IsNaN(l) || double.IsNaN(r))));
            }
        }
    }

    private static void MinMaxIntegers(int check)
    {
        var left = Opaque(Vector128.Create(1, -5, int.MaxValue, 0));
        var right = Opaque(Vector128.Create(2, -6, int.MinValue, 0));
        Expect(check, Vector128.MinNative(left, right) == Vector128.Create(1, -6, int.MinValue, 0));
        Expect(check, Vector128.MaxNative(left, right) == Vector128.Create(2, -5, int.MaxValue, 0));
        Expect(check, Vector128.MinNative(left.AsUInt32(), right.AsUInt32()) == Vector128.Create(1u, 0xFFFFFFFA, 0x7FFFFFFF, 0));
        Expect(check, Vector128.MaxNative(left.AsUInt64(), right.AsUInt64()) == Vector128.Max(left.AsUInt64(), right.AsUInt64()));
        Expect(check, Vector128.MinNative(left.AsByte(), right.AsByte()) == Vector128.Min(left.AsByte(), right.AsByte()));
    }

    // FusedMultiplyAdd rounds once, unless relaxed SIMD runs on a CPU without FMA, where it is a * b + c. The inputs are
    // random bits, sums that cancel to the product's rounding error or near it, and subnormal results; most of them differ
    // when rounded twice. The expected hash is the one x64's FMA instruction gives.
    private static void FusedMultiplyAddDouble(int check)
    {
        s_random = 88172645463325252;
        ulong scalar = 0, vector128 = 0, vector256 = 0, vector = 0, twice = 0;
        for (var index = 0; index < 4096; index++)
        {
            ulong p = Next(), q = Next(), r = Next();
            double x = BitConverter.UInt64BitsToDouble(p), y = BitConverter.UInt64BitsToDouble(q), z = BitConverter.UInt64BitsToDouble(r);
            if ((index & 3) != 0)
            {
                x = BitConverter.UInt64BitsToDouble((p & 0x800FFFFFFFFFFFFF) | ((1003 + (p >> 52) % 40) << 52));
                y = BitConverter.UInt64BitsToDouble((q & 0x800FFFFFFFFFFFFF) | ((1003 + (q >> 52) % 40) << 52));
                switch (index & 3)
                {
                    case 1: z = -(x * y); break;
                    case 2: z = BitConverter.UInt64BitsToDouble(BitConverter.DoubleToUInt64Bits(-(x * y)) + r % 5 - 2); break;
                    default: y *= Math.ScaleB(1, -1040); z = BitConverter.UInt64BitsToDouble(r & 0x803FFFFFFFFFFFFF); break;
                }
            }
            Hash(ref twice, x * y + z);
            Hash(ref scalar, Math.FusedMultiplyAdd(x, y, z));
            Hash(ref vector128, Vector128.FusedMultiplyAdd(Vector128.Create(x), Vector128.Create(y), Vector128.Create(z))[index & 1]);
            Hash(ref vector256, Vector256.FusedMultiplyAdd(Vector256.Create(x), Vector256.Create(y), Vector256.Create(z))[index & 3]);
            Hash(ref vector, Vector.FusedMultiplyAdd(new Vector<double>(x), new Vector<double>(y), new Vector<double>(z))[index & 1]);
        }
        const ulong Expected = 0x412C1AA8E51F175B;
        Expect(check, vector128 == scalar && vector256 == scalar && vector == scalar);
        Either(check, scalar == Expected, scalar == twice);
    }

    private static void FusedMultiplyAddSingle(int check)
    {
        s_random = 88172645463325252;
        ulong scalar = 0, vector128 = 0, vector = 0, twice = 0;
        for (var index = 0; index < 4096; index++)
        {
            uint p = (uint)Next(), q = (uint)Next(), r = (uint)Next();
            float x = BitConverter.UInt32BitsToSingle(p), y = BitConverter.UInt32BitsToSingle(q), z = BitConverter.UInt32BitsToSingle(r);
            if ((index & 3) != 0)
            {
                x = BitConverter.UInt32BitsToSingle((p & 0x807FFFFF) | ((107 + (p >> 23) % 40) << 23));
                y = BitConverter.UInt32BitsToSingle((q & 0x807FFFFF) | ((107 + (q >> 23) % 40) << 23));
                switch (index & 3)
                {
                    case 1: z = -(x * y); break;
                    case 2: z = BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(-(x * y)) + r % 5 - 2); break;
                    default: y *= MathF.ScaleB(1, -125); z = BitConverter.UInt32BitsToSingle(r & 0x81FFFFFF); break;
                }
            }
            Hash(ref twice, x * y + z);
            Hash(ref scalar, MathF.FusedMultiplyAdd(x, y, z));
            Hash(ref vector128, Vector128.FusedMultiplyAdd(Vector128.Create(x), Vector128.Create(y), Vector128.Create(z))[index & 3]);
            Hash(ref vector, Vector.FusedMultiplyAdd(new Vector<float>(x), new Vector<float>(y), new Vector<float>(z))[index & 3]);
        }
        const ulong Expected = 0x9CD4BD7B24777BBE;
        Expect(check, vector128 == scalar && vector == scalar);
        Either(check, scalar == Expected, scalar == twice);
    }

    private static ulong s_random;

    private static ulong Next()
    {
        s_random ^= s_random << 13;
        s_random ^= s_random >> 7;
        s_random ^= s_random << 17;
        return s_random;
    }

    private static void Hash(ref ulong hash, double value) =>
        Hash(ref hash, double.IsNaN(value) ? 0x7FF8000000000000 : BitConverter.DoubleToUInt64Bits(value));

    private static void Hash(ref ulong hash, float value) =>
        Hash(ref hash, (ulong)(float.IsNaN(value) ? 0x7FC00000 : BitConverter.SingleToUInt32Bits(value)));

    private static void Hash(ref ulong hash, ulong bits)
    {
        hash = (hash ^ bits) * 0x9E3779B97F4A7C15;
        hash ^= hash >> 29;
    }

    private static void ClampNative(int check) => Expect(check,
        Vector128.ClampNative(Opaque(Vector128.Create(-3f, 0.5f, 9f, 1f)), Vector128<float>.Zero, Vector128<float>.One)
            == Vector128.Create(0f, 0.5f, 1f, 1f));

    private static void VectorOfT(int check)
    {
        var values = Opaque(Vector128.Create(1.5f, -2.5f, 3.5f, 4f)).AsVector();
        Expect(check, Vector.MultiplyAddEstimate(values, new Vector<float>(2f), Vector<float>.One).AsVector128()
            == Vector128.Create(4f, -4f, 8f, 9f));
        Expect(check, Vector.ConvertToInt32Native(values).AsVector128() == Vector128.Create(1, -2, 3, 4));
        Expect(check, Vector.MinNative(values, Vector<float>.One).AsVector128() == Vector128.Create(1f, -2.5f, 1f, 1f));
        Expect(check, Vector.MaxNative(values, Vector<float>.One).AsVector128() == Vector128.Create(1.5f, 1f, 3.5f, 4f));
    }

    // These promise one result, so relaxed SIMD changes none of them.
    private static void ExactNeighbors(int check)
    {
        var nan = Opaque(Vector128.Create(float.NaN, 3e9f, -3e9f, -0f));
        Expect(check, Vector128.ConvertToInt32(nan) == Vector128.Create(0, int.MaxValue, int.MinValue, 0));
        Expect(check, Vector128.ConvertToUInt32(nan) == Vector128.Create(0u, 3000000000u, 0u, 0u));

        var min = Vector128.Min(nan, Vector128<float>.Zero);
        Expect(check, float.IsNaN(min[0]) && float.IsNegative(min[3]));
        Expect(check, float.IsNaN(Vector128.Max(nan, Vector128<float>.Zero)[0]));

        var bytes = Opaque(Vector128.Create((byte)16, 31, 127, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12));
        var shuffled = Vector128.Shuffle(bytes, bytes);
        Expect(check, shuffled[0] == 0 && shuffled[1] == 0 && shuffled[2] == 0 && shuffled[3] == 16);

        const float A = 1f + 1f / 4096;
        var a = Opaque(Vector128.Create(A));
        Expect(check, Vector128.FusedMultiplyAdd(a, a, Opaque(Vector128.Create(-(1f + 1f / 2048))))
            == Vector128.Create(1f / (4096f * 4096f)));
        Expect(check, (a * a + Opaque(Vector128.Create(-(1f + 1f / 2048)))) == Vector128<float>.Zero);
    }

    // Without the option a call throws, through a delegate too; with it, both are the instruction.
    private static void ClassSupport(int check)
    {
        Func<Vector128<short>, Vector128<short>, Vector128<short>> multiply = RelaxedSimd.MultiplyRoundedQ15Native;
        var half = Opaque(Vector128.Create((short)0x4000));
        var calls = 0;
        try
        {
            Expect(check, RelaxedSimd.MultiplyRoundedQ15Native(half, half) == Vector128.Create((short)0x2000));
            calls++;
        }
        catch (PlatformNotSupportedException)
        {
        }
        try
        {
            Expect(check, multiply(half, half) == Vector128.Create((short)0x2000));
            calls++;
        }
        catch (PlatformNotSupportedException)
        {
        }
        Expect(check, calls == (RelaxedSimd.IsSupported ? 2 : 0));
    }

    private static void ClassFloatingPoint(int check)
    {
        var a = Opaque(Vector128.Create(2f, -3f, 4f, 0.5f));
        var b = Opaque(Vector128.Create(5f, 6f, -7f, 8f));
        var c = Opaque(Vector128.Create(100f, 200f, 300f, 400f));
        Expect(check, RelaxedSimd.MultiplyAddEstimate(a, b, c) == Vector128.Create(110f, 182f, 272f, 404f));
        Expect(check, RelaxedSimd.MultiplyAddNegatedEstimate(a, b, c) == Vector128.Create(90f, 218f, 328f, 396f));
        Expect(check, RelaxedSimd.MinNative(a, b) == Vector128.Create(2f, -3f, -7f, 0.5f));
        Expect(check, RelaxedSimd.MaxNative(a, b) == Vector128.Create(5f, 6f, 4f, 8f));
        Expect(check, RelaxedSimd.ConvertToInt32Native(Opaque(Vector128.Create(1.9f, -2.9f, 3f, 0f))) == Vector128.Create(1, -2, 3, 0));
        Expect(check, RelaxedSimd.ConvertToUInt32Native(Opaque(Vector128.Create(1.9f, 2.9f, 3e9f, 0f)))
            == Vector128.Create(1u, 2u, 3000000000u, 0u));

        var x = Opaque(Vector128.Create(2d, -3d));
        var y = Opaque(Vector128.Create(5d, 6d));
        var z = Opaque(Vector128.Create(100d, 200d));
        Expect(check, RelaxedSimd.MultiplyAddEstimate(x, y, z) == Vector128.Create(110d, 182d));
        Expect(check, RelaxedSimd.MultiplyAddNegatedEstimate(x, y, z) == Vector128.Create(90d, 218d));
        Expect(check, RelaxedSimd.MinNative(x, y) == Vector128.Create(2d, -3d));
        Expect(check, RelaxedSimd.MaxNative(x, y) == Vector128.Create(5d, 6d));
        Expect(check, RelaxedSimd.ConvertToInt32Native(Opaque(Vector128.Create(-7.9d, 8.9d))) == Vector128.Create(-7, 8, 0, 0));
        Expect(check, RelaxedSimd.ConvertToUInt32Native(Opaque(Vector128.Create(7.9d, 3e9d))) == Vector128.Create(7u, 3000000000u, 0u, 0u));
    }

    // Every lane of each mask is all ones or all zeros, which selects whole lanes on every engine.
    private static void ClassSelects(int check)
    {
        Expect(check, Selects<sbyte>(RelaxedSimd.LaneSelectNative, 1, 2) && Selects<byte>(RelaxedSimd.LaneSelectNative, 1, 2));
        Expect(check, Selects<short>(RelaxedSimd.LaneSelectNative, 300, -2) && Selects<ushort>(RelaxedSimd.LaneSelectNative, 300, 2));
        Expect(check, Selects<int>(RelaxedSimd.LaneSelectNative, 70000, -2) && Selects<uint>(RelaxedSimd.LaneSelectNative, 70000, 2));
        Expect(check, Selects<long>(RelaxedSimd.LaneSelectNative, 1L << 40, -2) && Selects<ulong>(RelaxedSimd.LaneSelectNative, 1UL << 40, 2));
    }

    private static bool Selects<T>(Func<Vector128<T>, Vector128<T>, Vector128<T>, Vector128<T>> select, T left, T right)
        where T : INumber<T>
    {
        var mask = Vector128<T>.Zero;
        for (var lane = 0; lane < Vector128<T>.Count; lane += 2)
        {
            mask = mask.WithElement(lane, Vector128<T>.AllBitsSet[0]);
        }
        var selected = select(Opaque(Vector128.Create(left)), Opaque(Vector128.Create(right)), Opaque(mask));
        for (var lane = 0; lane < Vector128<T>.Count; lane++)
        {
            if (selected[lane] != (lane % 2 == 0 ? left : right)) return false;
        }
        return true;
    }

    private static void ClassIntegers(int check)
    {
        var bytes = Opaque(Vector128.Create((byte)10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25));
        var reversed = Opaque(Vector128.Create((byte)15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0));
        var swizzled = RelaxedSimd.SwizzleNative(bytes, reversed);
        Expect(check, swizzled == Vector128.Create((byte)25, 24, 23, 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10));
        Expect(check, RelaxedSimd.SwizzleNative(bytes.AsSByte(), reversed.AsSByte()) == swizzled.AsSByte());

        var product = RelaxedSimd.MultiplyRoundedQ15Native(
            Opaque(Vector128.Create(short.MinValue, 0x4000, -0x4000, 1, short.MaxValue, 0, 100, -100)),
            Opaque(Vector128.Create(short.MinValue, 0x4000, 0x4000, 0x4000, short.MaxValue, 5, 0x2000, 0x2000)));
        Either(check, product[0] == short.MaxValue, product[0] == short.MinValue);
        Expect(check, product[1] == 0x2000 && product[2] == -0x2000 && product[3] == 1 && product[4] == 32766);
        Expect(check, product[5] == 0 && product[6] == 25 && product[7] == -25);

        // The extreme pairs fit 16 bits: 2 * 127 * 127 and 2 * -128 * 127.
        var weights = Opaque(Vector128.Create(127, 127, -128, -128, 1, 2, 3, 4, -5, 6, -7, 8, 0, 0, 0, 1));
        var inputs = Opaque(Vector128.Create((byte)127, 127, 127, 127, 10, 20, 30, 40, 1, 2, 3, 4, 127, 127, 127, 127));
        Expect(check, RelaxedSimd.DotProductNative(weights, inputs)
            == Vector128.Create(32258, -32512, 50, 250, 7, 11, 0, 127));
        Expect(check, RelaxedSimd.DotProductAddNative(weights, inputs, Opaque(Vector128.Create(1000, 2000, 3000, 4000)))
            == Vector128.Create(746, 2300, 3018, 4127));
    }

    private static void DocumentedDotProduct(int check)
    {
        var weights = new sbyte[37];
        var inputs = new byte[37];
        var expected = 0;
        for (var i = 0; i < weights.Length; i++)
        {
            weights[i] = (sbyte)(i * 29 - 128);
            inputs[i] = (byte)(127 - i * 3);
            expected += weights[i] * inputs[i];
        }
        Expect(check, Dot(weights, inputs) == expected);
    }

    // The example of docs/optimization.md.
    private static int Dot(ReadOnlySpan<sbyte> weights, ReadOnlySpan<byte> inputs)
    {
        var total = 0;
        var i = 0;
        if (RelaxedSimd.IsSupported)
        {
            var sum = Vector128<int>.Zero;
            for (; i <= weights.Length - 16; i += 16)
            {
                sum = RelaxedSimd.DotProductAddNative(
                    Vector128.Create(weights.Slice(i, 16)),
                    Vector128.Create(inputs.Slice(i, 16)),
                    sum);
            }
            total = Vector128.Sum(sum);
        }
        for (; i < weights.Length; i++)
        {
            total += weights[i] * inputs[i];
        }
        return total;
    }

    private static void Expect(int check, bool holds)
    {
        if (!holds)
        {
            s_failures |= 1 << check;
        }
    }

    // The result is the one plain SIMD gives, or the other one the documentation allows.
    private static void Either(int check, bool plain, bool other)
    {
        Expect(check, plain || other);
        if (!plain && other)
        {
            s_choices |= 1 << check;
        }
    }

    // Keeps the compiler from computing the results itself.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector128<T> Opaque<T>(Vector128<T> value) => value;
}

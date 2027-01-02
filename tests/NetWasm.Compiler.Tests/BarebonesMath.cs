// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Numerics;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Compiled into the tests, and as a barebones program: both return the same. The low four bits of the input choose what runs, the
// other eight its numbers. What .NET leaves to a C library, whose last bit may differ, is compared to nine digits.
internal static class BarebonesMath
{
    public const int Count = 16;

    private static ReadOnlySpan<double> Doubles =>
    [
        0, -0d, 0.5, -1.5, 2.5, 3.7, -7.25, 1e-3, 1234.5678, 4503599627370497.5, 1e300, 4e-320,
        double.PositiveInfinity, double.NegativeInfinity, double.NaN, -0.49999999999999994,
    ];

    private static ReadOnlySpan<float> Floats =>
    [
        0, -0f, 0.5f, -1.5f, 2.5f, 3.7f, -7.25f, 1e-3f, 1234.5678f, 8388609f, 1e38f, 1e-41f,
        float.PositiveInfinity, float.NegativeInfinity, float.NaN, -0.49999997f,
    ];

    private static ReadOnlySpan<long> Longs =>
    [
        0, 1, -1, 2, 7, -100, 255, 65536, 0x7FFFFFFF, -0x80000000L, 0x100000001, 0x123456789ABCDEF, long.MaxValue, long.MinValue + 1, 1L << 40, -3,
    ];

    public static int Run(int input)
    {
        int first = input >> 4 & 15, second = input >> 8 & 15;
        double x = Doubles[first], y = Doubles[second];
        float f = Floats[first], g = Floats[second];
        long a = Longs[first], b = Longs[second];
        return (input & 15) switch
        {
            0 => Rounded(x, second),
            1 => Bits(Math.Min(x, y)) * 31 + Bits(Math.Max(x, y)) * 7 + Bits(Math.CopySign(x, y)) + Bits(Math.MinMagnitude(x, y)) * 3 + Bits(Math.MaxMagnitude(x, y)),
            2 => Bits(Math.IEEERemainder(x, y)) + Bits(Math.FusedMultiplyAdd(x, y, x)) * 5 + Bits(Math.BitIncrement(x)) * 3 + Bits(Math.BitDecrement(x)) + Bits(x % y) * 11,
            3 => Bits(Math.ScaleB(x, second * 40 - 300)) + (x == 0 || double.IsNaN(x) ? 0 : Math.ILogB(x)) + (double.IsNaN(x) ? 0 : Math.Sign(x)) * 1000,
            4 => Kinds(x, f),
            5 => Digits(Circular(x, second)),
            6 => Digits(Logarithmic(x, second)),
            7 => Digits(Circular(f, second)),
            8 => Bits(MathF.Min(f, g)) * 31 + Bits(MathF.Max(f, g)) * 7 + Bits(MathF.CopySign(f, g)) + Bits(MathF.IEEERemainder(f, g)) * 3 + Bits(MathF.FusedMultiplyAdd(f, g, f)) + Bits(f % g) * 13,
            9 => Bits(MathF.Round(f)) + Bits(MathF.Floor(f)) * 3 + Bits(MathF.Ceiling(f)) * 5 + Bits(MathF.Truncate(f)) * 7 + Bits(MathF.Round(f, (MidpointRounding)(second % 5))) * 11,
            10 => Integers(a, b),
            11 => Wide(a, b),
            12 => CountedBits((uint)a, (ulong)b, second),
            13 => Bytes(a, x),
            14 => (int)Math.Clamp(a, -50, 50) + Math.Clamp((int)b, -9, 9) * 100 + Bits(Math.Clamp(!double.IsNaN(x) ? x : 1, -2, 2)),
            _ => BinaryPrimitives.ReverseEndianness((int)a) ^ BinaryPrimitives.ReverseEndianness((short)b) ^ (int)BinaryPrimitives.ReverseEndianness((ulong)b),
        };
    }

    private static double Circular(double x, int function) => function switch
    {
        0 => Math.Sin(x),
        1 => Math.Cos(x),
        2 => Math.Tan(x),
        3 => Math.Atan(x),
        4 => Math.Atan2(x, 2),
        5 => Math.Sinh(x),
        6 => Math.Cosh(x),
        7 => Math.Tanh(x),
        8 => Math.Asin(x),
        9 => Math.Acos(x),
        10 => Math.Asinh(x),
        11 => Math.Acosh(x),
        12 => Math.Atanh(x),
        13 => Math.Cbrt(x),
        14 => Math.Sqrt(x),
        _ => Math.SinCos(x).Sin + Math.SinCos(x).Cos,
    };

    private static double Logarithmic(double x, int function) => function switch
    {
        0 => Math.Exp(x),
        1 => Math.Log(x),
        2 => Math.Log2(x),
        3 => Math.Log10(x),
        4 => Math.Log(x, 3),
        _ => Math.Pow(x, function - 8),
    };

    private static float Circular(float x, int function) => function switch
    {
        0 => MathF.Sin(x),
        1 => MathF.Cos(x),
        2 => MathF.Tan(x),
        3 => MathF.Atan(x),
        4 => MathF.Atan2(x, 2),
        5 => MathF.Sinh(x),
        6 => MathF.Cosh(x),
        7 => MathF.Tanh(x),
        8 => MathF.Asin(x),
        9 => MathF.Acos(x),
        10 => MathF.Asinh(x),
        11 => MathF.Acosh(x),
        12 => MathF.Atanh(x),
        13 => MathF.Cbrt(x),
        14 => MathF.Sqrt(x),
        _ => MathF.Exp(x) + MathF.Pow(x, 2),
    };

    private static int Rounded(double x, int mode) => Bits(Math.Round(x)) + Bits(Math.Floor(x)) * 3 + Bits(Math.Ceiling(x)) * 5 + Bits(Math.Truncate(x)) * 7 +
        Bits(Math.Round(x, (MidpointRounding)(mode % 5))) * 11 + Bits(Math.Abs(x)) * 13;

    private static int Kinds(double x, float f) =>
        (double.IsNaN(x) ? 1 : 0) | (double.IsFinite(x) ? 2 : 0) | (double.IsInfinity(x) ? 4 : 0) | (double.IsNegative(x) && !double.IsNaN(x) ? 8 : 0) | (double.IsNormal(x) ? 16 : 0) |
        (double.IsSubnormal(x) ? 32 : 0) | (double.IsPositiveInfinity(x) ? 64 : 0) | (double.IsNegativeInfinity(x) ? 128 : 0) |
        (float.IsNaN(f) ? 1 << 8 : 0) | (float.IsFinite(f) ? 2 << 8 : 0) | (float.IsInfinity(f) ? 4 << 8 : 0) | (float.IsNegative(f) && !float.IsNaN(f) ? 8 << 8 : 0) |
        (float.IsNormal(f) ? 16 << 8 : 0) | (float.IsSubnormal(f) ? 32 << 8 : 0) | (float.IsPositiveInfinity(f) ? 64 << 8 : 0) | (float.IsNegativeInfinity(f) ? 128 << 8 : 0);

    private static int Integers(long a, long b)
    {
        int left = (int)a == int.MinValue ? 9 : (int)a, right = (int)b | 1;
        var (quotient, remainder) = Math.DivRem(left, right);
        long whole = Math.DivRem(a, b | 1, out long rest);
        return quotient * 31 + remainder + (int)(whole ^ rest) * 7 + Math.Abs(left) + Math.Sign(b) * 3 + Math.Max(left, right) * 5 + (int)Math.Min((ulong)a, (ulong)b) +
            Math.Max((byte)a, (byte)b) + Math.Min((short)a, (short)b);
    }

    private static int Wide(long a, long b)
    {
        ulong high = Math.BigMul((ulong)a, (ulong)b, out ulong low);
        long signedHigh = Math.BigMul(a, b, out long signedLow);
        return Folded(high) + Folded(low) * 3 + Folded((ulong)signedHigh) * 5 + Folded((ulong)signedLow) * 7 + Folded((ulong)Math.BigMul((int)a, (int)b)) * 11;
    }

    private static int CountedBits(uint x, ulong y, int offset) =>
        BitOperations.PopCount(x) + BitOperations.PopCount(y) * 3 + BitOperations.LeadingZeroCount(x) * 5 + BitOperations.LeadingZeroCount(y) * 7 + BitOperations.TrailingZeroCount(x) * 11 +
        BitOperations.TrailingZeroCount(y) * 13 + BitOperations.Log2(x) * 17 + BitOperations.Log2(y) * 19 + (int)BitOperations.RotateLeft(x, offset) + Folded(BitOperations.RotateRight(y, offset)) +
        (BitOperations.IsPow2(x) ? 1000 : 0) + (int)BitOperations.RoundUpToPowerOf2(x >> 1) + Folded(BitOperations.RoundUpToPowerOf2(y >> 2));

    private static int Bytes(long a, double x)
    {
        Span<byte> bytes = stackalloc byte[24];
        BinaryPrimitives.WriteInt64BigEndian(bytes, a);
        BinaryPrimitives.WriteDoubleLittleEndian(bytes[8..], !double.IsNaN(x) ? x : 0);
        BinaryPrimitives.WriteUInt16BigEndian(bytes[16..], (ushort)a);
        BinaryPrimitives.WriteSingleBigEndian(bytes[18..], a);
        int result = BinaryPrimitives.ReadInt32BigEndian(bytes[3..]) + BinaryPrimitives.ReadInt16LittleEndian(bytes[9..]) * 3 + (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes[17..]) * 5 +
            Folded(BinaryPrimitives.ReadUInt64BigEndian(bytes[5..])) + Bits(BinaryPrimitives.ReadDoubleLittleEndian(bytes[8..]));
        return BinaryPrimitives.TryReadInt64LittleEndian(bytes[17..], out _) || BinaryPrimitives.TryWriteInt32BigEndian(bytes[21..], 1) ? -1 : result;
    }

    private static int Digits(double value) => double.IsNaN(value) ? -1 : value == 0 || double.IsInfinity(value) ? Bits(value) : Digits(value, 1e9);

    private static int Digits(float value) => float.IsNaN(value) ? -1 : value == 0 || float.IsInfinity(value) ? Bits(value) : Digits(value, 1e4);

    // The first digits of a number and its size.
    private static int Digits(double value, double scale)
    {
        int exponent = Math.ILogB(value);
        return (int)Math.Round(Math.ScaleB(value, -exponent) * scale) + exponent * 1000;
    }

    private static int Bits(double value) => double.IsNaN(value) ? 99 : Folded(BitConverter.DoubleToUInt64Bits(value));

    private static int Bits(float value) => float.IsNaN(value) ? 99 : BitConverter.SingleToInt32Bits(value);

    private static int Folded(ulong value) => (int)(value ^ value >> 32);
}

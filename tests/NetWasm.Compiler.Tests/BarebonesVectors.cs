// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs of 128-bit vectors, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs this file as part of
// the tests, and BarebonesVectorCompilationTests compiles it as a barebones program.
internal static class BarebonesVectors
{
    public const int Count = 13;

    // The low 4 bits choose the program, and the next 8 its values.
    public static int Run(int input)
    {
        int seed = input >> 4;
        return (input & 15) switch
        {
            0 => Integers<byte>(seed) ^ Rotate(Integers<sbyte>(seed)),
            1 => Integers<short>(seed) ^ Rotate(Integers<ushort>(seed)),
            2 => Integers<int>(seed) ^ Rotate(Integers<uint>(seed)),
            3 => Integers<long>(seed) ^ Rotate(Integers<ulong>(seed)),
            4 => Common<float>(seed) ^ Rotate(Common<double>(seed)),
            5 => Native<nint>(seed) ^ Rotate(Native<nuint>(seed)),
            6 => Floats(seed),
            7 => Widths(seed),
            8 => Conversions(seed),
            9 => Shifts(seed) ^ Rotate(Shuffles(seed)),
            10 => InMemory(seed),
            11 => Loops(seed),
            12 => CountSpaces(" ab  c d   efgh i  jk l mn    op ".AsSpan(seed % 17)) * 1000 + Casts(seed),
            _ => 0,
        };
    }

    private static int CountSpaces(ReadOnlySpan<char> text)
    {
        ref ushort first = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<char, ushort>(text));
        Vector128<ushort> space = Vector128.Create((ushort)' ');
        int count = 0, index = 0;
        for (; index <= text.Length - Vector128<ushort>.Count; index += Vector128<ushort>.Count)
        {
            Vector128<ushort> matches = Vector128.Equals(Vector128.LoadUnsafe(ref first, (nuint)index), space);
            count += BitOperations.PopCount(matches.ExtractMostSignificantBits());
        }
        for (; index < text.Length; index++)
        {
            if (text[index] == ' ') count++;
        }
        return count;
    }

    // To larger, smaller and equal elements, with bytes left over.
    private static int Casts(int seed)
    {
        Span<byte> bytes = stackalloc byte[31];
        for (int index = 0; index < bytes.Length; index++) bytes[index] = (byte)(seed + index * 5);
        Span<byte> part = bytes[..(seed % 32)];
        Span<int> numbers = MemoryMarshal.Cast<byte, int>(part);
        foreach (ref int number in numbers) number += 1;
        ReadOnlySpan<short> halves = MemoryMarshal.Cast<int, short>((ReadOnlySpan<int>)numbers);
        int hash = numbers.Length * 100 + halves.Length * 10 + MemoryMarshal.Cast<byte, sbyte>(part).Length;
        foreach (short half in halves) hash = hash * 31 + half;
        foreach (byte value in bytes) hash = hash * 31 + value;
        return hash;
    }

    private static int Rotate(int value) => value << 7 | (int)((uint)value >> 25);

    // Values with every sign, zeros, ones and values that repeat, as bytes any element type can read.
    private static Vector128<T> Values<T>(int seed, int which)
    {
        Span<byte> bytes = stackalloc byte[16];
        uint state = (uint)(seed * 31 + which * 7919 + 1);
        for (int index = 0; index < 16; index++)
        {
            state = state * 1103515245 + 12345;
            bytes[index] = (byte)((state >> 16 & 7) == 0 ? 0 : (state >> 19 & 3) == 0 ? 255 : state >> 22);
        }
        if (typeof(T) == typeof(float)) return Vector128.Create(bytes[0] - 100f, bytes[1] * 0.25f, -bytes[2], bytes[3] / 3f).As<float, T>();
        if (typeof(T) == typeof(double)) return Vector128.Create(bytes[0] - 100.5, bytes[1] / 7.0).As<double, T>();
        if (typeof(T) == typeof(nint)) return Vector128.Create((nint)(bytes[0] - 100)).As<nint, T>();
        if (typeof(T) == typeof(nuint)) return Vector128.Create((nuint)bytes[0]).As<nuint, T>();
        return Vector128.Create(bytes[0], bytes[1], bytes[2], bytes[3], bytes[4], bytes[5], bytes[6], bytes[7],
            bytes[8], bytes[9], bytes[10], bytes[11], bytes[12], bytes[13], bytes[14], bytes[15]).As<byte, T>();
    }

    private static int Hash<T>(Vector128<T> vector)
    {
        // A number that is none has one of many forms.
        if (typeof(T) == typeof(float)) vector = Vector128.ConditionalSelect(Vector128.Equals(vector, vector), vector, Vector128<T>.Zero);
        if (typeof(T) == typeof(double)) vector = Vector128.ConditionalSelect(Vector128.Equals(vector, vector), vector, Vector128<T>.Zero);
        Vector128<int> lanes = vector.AsInt32();
        return ((lanes.GetElement(0) * 31 + lanes[1]) * 31 + lanes[2]) * 31 + lanes.GetElement(3);
    }

    private static int Hash(bool first, bool second, bool third) => (first ? 1 : 0) + (second ? 2 : 0) + (third ? 4 : 0);

    // What every element type has.
    private static int Common<T>(int seed)
    {
        Vector128<T> left = Values<T>(seed, 1);
        Vector128<T> right = Values<T>(seed, 2);
        Vector128<T> mixed = Vector128.ConditionalSelect(Vector128.Equals(Values<T>(seed >> 2, 3), left), left, right);
        T first = left.ToScalar();
        int hash = Hash(left + right) + 3 * Hash(left - right) + 5 * Hash(left * right) + 7 * Hash(-left) + 11 * Hash(+mixed);
        hash = hash * 31 + Hash(Vector128.Min(left, right)) + 3 * Hash(Vector128.Max(left, right)) + 5 * Hash(Vector128.Abs(left));
        hash = hash * 31 + Hash(Vector128.Clamp(left, Vector128<T>.Zero, right)) + 3 * Hash(left * first) + 5 * Hash(first * right);
        // Not Create of the dot product: on ARM64 desktop .NET 10 and 11 set only the first lane of that once the method is optimized.
        hash = hash * 31 + Hash(Vector128.Create(Vector128.Sum(left))) + 3 * Hash(Vector128.CreateScalar(Vector128.Dot(left, right)));
        hash = hash * 31 + Hash(Vector128<T>.One) + 3 * Hash(Vector128<T>.Indices) + 5 * Hash(Vector128<T>.AllBitsSet);
        hash = hash * 31 + Hash(Vector128.CreateSequence(first, right.ToScalar())) + 3 * Hash(Vector128.CreateScalar(first));
        hash = hash * 31 + Hash(Vector128.Equals(left, right)) + 3 * Hash(Vector128.GreaterThan(left, right)) + 5 * Hash(Vector128.LessThan(left, right));
        hash = hash * 31 + Hash(Vector128.GreaterThanOrEqual(left, right)) + 3 * Hash(Vector128.LessThanOrEqual(left, right));
        hash = hash * 31 + Hash(Vector128.EqualsAll(left, mixed), Vector128.EqualsAny(left, mixed), left == mixed);
        hash = hash * 31 + Hash(Vector128.GreaterThanAll(left, right), Vector128.GreaterThanAny(left, right), left != mixed);
        hash = hash * 31 + Hash(Vector128.LessThanAll(left, right), Vector128.LessThanAny(left, right), left.Equals(mixed));
        hash = hash * 31 + Hash(Vector128.GreaterThanOrEqualAll(left, right), Vector128.GreaterThanOrEqualAny(left, right), false);
        hash = hash * 31 + Hash(Vector128.LessThanOrEqualAll(left, right), Vector128.LessThanOrEqualAny(left, right), Vector128<T>.IsSupported);
        hash = hash * 31 + Hash(Vector128.All(left, first), Vector128.Any(right, first), Vector128.None(right, first));
        hash = hash * 31 + Hash(left.WithElement(1, first)) + 3 * Hash(Vector128.IsZero(left)) + 5 * Hash(Vector128.IsNaN(left));
        hash = hash * 31 + Vector128.IndexOf(right, first) + 3 * Vector128.IndexOf(left, first);
        return hash;
    }

    // A vector has four native integers in 32-bit WebAssembly and two on desktop. The first two are the same.
    private static int Native<T>(int seed)
    {
        Vector128<T> left = Values<T>(seed, 1);
        Vector128<T> right = Values<T>(seed, 2);
        int hash = First(left + right) + 3 * First(left - right) + 5 * First(left * right) + 7 * First(Vector128<T>.Indices);
        hash = hash * 31 + First(Vector128.Min(left, right)) + 3 * First(Vector128.Max(left, right)) + 5 * First(left & right);
        hash = hash * 31 + First(Vector128.Equals(left, right)) + 3 * First(Vector128.LessThan(left, right)) + 5 * First(-left);
        return hash * 31 + Hash(left == right, Vector128.EqualsAny(left, right), Vector128<T>.IsSupported);
    }

    private static int First<T>(Vector128<T> vector) =>
        typeof(T) == typeof(nint) ? (int)vector.AsNInt().GetElement(0) * 31 + (int)vector.AsNInt()[1]
            : (int)vector.AsNUInt().GetElement(0) * 31 + (int)vector.AsNUInt()[1];

    private static int Integers<T>(int seed)
    {
        Vector128<T> left = Values<T>(seed, 4);
        Vector128<T> right = Values<T>(seed, 5);
        Vector128<T> equal = Vector128.Equals(left & Vector128<T>.One, right & Vector128<T>.One);
        T first = right.GetElement(seed % Vector128<T>.Count);
        int hash = Common<T>(seed) * 31 + Hash(left & right) + 3 * Hash(left | right) + 5 * Hash(left ^ right) + 7 * Hash(~left);
        hash = hash * 31 + Hash(Vector128.AndNot(left, right)) + 3 * Hash(Vector128.OnesComplement(right)) + 5 * Hash(Vector128.Xor(left, right));
        hash = hash * 31 + (int)left.ExtractMostSignificantBits() + 3 * (int)equal.ExtractMostSignificantBits();
        hash = hash * 31 + Vector128.Count(right, first) + 3 * Vector128.IndexOf(right, first) + 5 * Vector128.LastIndexOf(right, first);
        hash = hash * 31 + Vector128.CountWhereAllBitsSet(equal) + 3 * Vector128.IndexOfWhereAllBitsSet(equal) + 5 * Vector128.LastIndexOfWhereAllBitsSet(equal);
        hash = hash * 31 + Hash(Vector128.AllWhereAllBitsSet(equal), Vector128.AnyWhereAllBitsSet(equal), Vector128.NoneWhereAllBitsSet(equal));
        Vector128<T> divisor = Vector128.ConditionalSelect(Vector128.Equals(right, Vector128<T>.Zero) | Vector128.Equals(right, Vector128<T>.AllBitsSet), Vector128<T>.One, right);
        return hash * 31 + Hash(left / divisor);
    }

    private static int Floats(int seed)
    {
        Vector128<double> values = Values<double>(seed, 6) / 4.0;
        Vector128<float> singles = Values<float>(seed, 7) / Values<float>(seed, 8);
        Vector128<double> special = values.WithElement(seed & 1, (seed >> 1 & 3) switch { 0 => double.NaN, 1 => double.PositiveInfinity, 2 => -0.0, _ => 1e300 });
        int hash = Hash(Vector128.Floor(values)) + 3 * Hash(Vector128.Ceiling(values)) + 5 * Hash(Vector128.Truncate(values)) + 7 * Hash(Vector128.Round(values));
        hash = hash * 31 + Hash(Vector128.Floor(singles)) + 3 * Hash(Vector128.Ceiling(singles)) + 5 * Hash(Vector128.Truncate(singles)) + 7 * Hash(Vector128.Round(singles));
        hash = hash * 31 + Hash(Vector128.Sqrt(Vector128.Abs(values))) + 3 * Hash(Vector128.Sqrt(Vector128.Abs(singles)));
        hash = hash * 31 + Hash(Vector128.Min(special, values)) + 3 * Hash(Vector128.Max(special, values)) + 5 * Hash(Vector128.IsNaN(special));
        hash = hash * 31 + Hash(special == values, special.Equals(special), Vector128.EqualsAny(special, special));
        hash = hash * 31 + Vector128.CountWhereAllBitsSet(Vector128.IsNaN(special)) + 3 * Vector128.IndexOfWhereAllBitsSet(Vector128.Equals(special, special));
        return hash * 31 + Vector128.IndexOf(special, double.NaN) + 3 * (int)singles.ExtractMostSignificantBits();
    }

    private static int Widths(int seed)
    {
        Vector128<sbyte> bytes = Values<sbyte>(seed, 9);
        Vector128<short> shorts = Values<short>(seed, 10);
        Vector128<int> ints = Values<int>(seed, 11);
        (Vector128<short> lower, Vector128<short> upper) = Vector128.Widen(bytes);
        int hash = Hash(lower) + 3 * Hash(upper) + 5 * Hash(Vector128.Narrow(lower, shorts));
        (Vector128<ushort> low, Vector128<ushort> high) = Vector128.Widen(bytes.AsByte());
        hash = hash * 31 + Hash(low) + 3 * Hash(high) + 5 * Hash(Vector128.Narrow(high, low));
        hash = hash * 31 + Hash(Vector128.WidenLower(shorts)) + 3 * Hash(Vector128.WidenUpper(shorts)) + 5 * Hash(Vector128.Narrow(ints, ints * 3));
        hash = hash * 31 + Hash(Vector128.WidenLower(shorts.AsUInt16())) + 3 * Hash(Vector128.WidenUpper(shorts.AsUInt16())) + 5 * Hash(Vector128.Narrow(ints.AsUInt32(), ints.AsUInt32()));
        hash = hash * 31 + Hash(Vector128.WidenLower(ints)) + 3 * Hash(Vector128.WidenUpper(ints)) + 5 * Hash(Vector128.Narrow(ints.AsInt64(), shorts.AsInt64()));
        hash = hash * 31 + Hash(Vector128.WidenLower(ints.AsUInt32())) + 3 * Hash(Vector128.WidenUpper(ints.AsUInt32())) + 5 * Hash(Vector128.Narrow(ints.AsUInt64(), shorts.AsUInt64()));
        Vector128<float> singles = Values<float>(seed, 12);
        return hash * 31 + Hash(Vector128.WidenLower(singles)) + 3 * Hash(Vector128.WidenUpper(singles)) + 5 * Hash(Vector128.Narrow(Values<double>(seed, 13), Vector128.WidenLower(singles)));
    }

    private static int Conversions(int seed)
    {
        Vector128<int> ints = Values<int>(seed, 14);
        Vector128<long> longs = Values<long>(seed, 15);
        int hash = Hash(Vector128.ConvertToSingle(ints)) + 3 * Hash(Vector128.ConvertToSingle(ints.AsUInt32()));
        hash = hash * 31 + Hash(Vector128.ConvertToDouble(longs)) + 3 * Hash(Vector128.ConvertToDouble(longs.AsUInt64()));
        Vector128<float> singles = Values<float>(seed, 16).WithElement(seed & 3, (seed >> 2 & 3) switch { 0 => float.NaN, 1 => 1e20f, 2 => -1e20f, _ => 2.75f });
        Vector128<double> doubles = Values<double>(seed, 17).WithElement(seed & 1, (seed >> 1 & 3) switch { 0 => double.NaN, 1 => 1e200, 2 => -1e200, _ => -2.75 });
        hash = hash * 31 + Hash(Vector128.ConvertToInt32(singles)) + 3 * Hash(Vector128.ConvertToUInt32(singles));
        return hash * 31 + Hash(Vector128.ConvertToInt64(doubles)) + 3 * Hash(Vector128.ConvertToUInt64(doubles));
    }

    private static int Shifts(int seed)
    {
        int count = seed % 70;
        int hash = Hash(Values<sbyte>(seed, 18) << count) + 3 * Hash(Values<sbyte>(seed, 18) >> count) + 5 * Hash(Values<sbyte>(seed, 18) >>> count);
        hash = hash * 31 + Hash(Vector128.ShiftLeft(Values<short>(seed, 19), count)) + 3 * Hash(Vector128.ShiftRightArithmetic(Values<short>(seed, 19), count)) + 5 * Hash(Vector128.ShiftRightLogical(Values<short>(seed, 19), count));
        hash = hash * 31 + Hash(Values<int>(seed, 20) << 3) + 3 * Hash(Values<int>(seed, 20) >> count) + 5 * Hash(Values<uint>(seed, 20) >> count);
        return hash * 31 + Hash(Values<long>(seed, 21) << count) + 3 * Hash(Values<long>(seed, 21) >> count) + 5 * Hash(Values<ulong>(seed, 21) >>> 9);
    }

    private static int Shuffles(int seed)
    {
        Vector128<byte> bytes = Values<byte>(seed, 22);
        int hash = Hash(Vector128.Shuffle(bytes, Values<byte>(seed, 23))) + 3 * Hash(Vector128.Shuffle(bytes, Values<byte>(seed, 23) & Vector128.Create((byte)15)));
        hash = hash * 31 + Hash(Vector128.Shuffle(bytes.AsInt16(), Vector128.Create(7, 6, 5, 4, 3, 2, 1, (short)seed)));
        hash = hash * 31 + Hash(Vector128.Shuffle(bytes.AsInt32(), Vector128.Create(3, 1, 9, 0))) + 3 * Hash(Vector128.Shuffle(bytes.AsInt32(), Vector128.Create(seed & 3)));
        return hash * 31 + Hash(Vector128.Shuffle(Values<double>(seed, 24), Vector128.Create(1L, seed & 1))) + 3 * Hash(Vector128.ShuffleNative(bytes.AsUInt64(), Vector128.Create(1UL, 0)));
    }

    private static unsafe int InMemory(int seed)
    {
        Span<int> values = stackalloc int[24];
        for (int index = 0; index < values.Length; index++) values[index] = index * seed - 300;
        Vector128<int> first = Vector128.Create<int>(values.Slice(seed % 21));
        ref int start = ref values[0];
        Vector128<int> second = Vector128.LoadUnsafe(ref start, (nuint)(seed % 17));
        first.CopyTo(values.Slice(3));
        second.StoreUnsafe(ref start, 9);
        (first + second).StoreUnsafe(ref values[14]);
        bool fits = first.TryCopyTo(values.Slice(24 - seed % 8));
        fixed (int* memory = values)
        {
            Vector128.Store(Vector128.Load(memory + 1) - first, memory + 19);
            first = *(Vector128<int>*)(memory + 2);
        }
        int hash = Hash(first) + (fits ? 1 : 0);
        foreach (int value in values) hash = hash * 31 + value;
        return hash;
    }

    // Loops that O3 and Oz make vector code of.
    private static int Loops(int seed)
    {
        int length = seed % 41;
        Span<int> left = stackalloc int[41];
        Span<int> right = stackalloc int[41];
        Span<byte> bytes = stackalloc byte[41];
        left = left[..length];
        right = right[..length];
        bytes = bytes[..length];
        for (int index = 0; index < left.Length; index++) left[index] = index * 77 - seed;
        for (int index = 0; index < right.Length; index++) right[index] = seed;
        for (int index = 0; index < bytes.Length; index++) bytes[index] = (byte)(index * seed);
        for (int index = 0; index < left.Length; index++) left[index] = left[index] * 3 + right[index];
        int sum = 0, least = int.MaxValue, greatest = 0, bits = 0, over = 0;
        long wide = 0;
        for (int index = 0; index < left.Length; index++) sum += left[index];
        for (int index = 0; index < left.Length; index++) wide += left[index];
        for (int index = 0; index < left.Length; index++) least = Math.Min(least, left[index]);
        for (int index = 0; index < bytes.Length; index++) greatest = Math.Max(greatest, bytes[index]);
        for (int index = 0; index < bytes.Length; index++) bits ^= bytes[index];
        for (int index = 0; index < left.Length; index++) if (left[index] > 500) over++;
        return ((((sum * 31 + (int)wide) * 31 + least) * 31 + greatest) * 31 + bits) * 31 + over;
    }
}

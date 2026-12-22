// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A program or library may declare a type named as one of CoreLib's whose methods the compiler replaces with its own
// code or reasons about, as libraries for older frameworks declare their own MathF or BitOperations; C# then binds the
// program's calls to it, and they run what it wrote, as on desktop .NET, whose JIT treats only CoreLib's methods so.
// Against desktop .NET 11 at every level, each namesake doing what CoreLib's would not: Math.Sqrt (which counts its
// calls), MathF.Abs, BitOperations.PopCount, BitConverter.DoubleToInt64Bits, Unsafe.SizeOf, Math.Max in a reduction
// loop (the smaller), Unsafe.Add in an elementwise loop (no offset), Unsafe.BitCast (default), Unsafe.As of a local
// (throws), MemoryExtensions.SequenceEqual of literal bytes (always equal), SpanHelpers.Memmove of a known length
// (copies nothing) and Vector128, whose Create keeps its value in the first lane only whose GetElement counts from the
// last and whose struct is 24 bytes, with an elementwise loop beside it that the compiler vectorizes with CoreLib's own
// Vector128.
public sealed class NamesakeIntrinsicCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AProgramsOwnNamesakesRunItsCode(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "NamesakeIntrinsicCorpus",
            "NetWasm.Correctness.NamesakeIntrinsic",
            Source,
            [.. Enumerable.Range(0, 14)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #pragma warning disable CS0436
        using System.Runtime.CompilerServices;

        namespace System
        {
            public static class Math
            {
                public static int Calls;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static double Sqrt(double value)
                {
                    Calls++;
                    return value + 1;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Max(int left, int right) => left < right ? left : right;
            }

            public static class MemoryExtensions
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static bool SequenceEqual<T>(ReadOnlySpan<T> span, ReadOnlySpan<T> other) => true;
            }

            public static class SpanHelpers
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Memmove(ref byte destination, ref byte source, nuint length)
                {
                }
            }

            public static class MathF
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static float Abs(float value) => value - 2;
            }

            public static class BitConverter
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static long DoubleToInt64Bits(double value) => (long)value * 3;
            }
        }

        namespace System.Runtime.Intrinsics
        {
            public struct Vector128<T> where T : struct
            {
                public T First;
                public T Second;
                public long Third;
                public long Fourth;
            }

            public static class Vector128
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static Vector128<T> Create<T>(T value) where T : struct => new() { First = value, Third = 7, Fourth = 11 };

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static T GetElement<T>(this Vector128<T> vector, int index) where T : struct =>
                    index == 0 ? vector.Second : vector.First;
            }
        }

        namespace System.Numerics
        {
            public static class BitOperations
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int PopCount(uint value) => (int)(value % 7);
            }
        }

        namespace System.Runtime.CompilerServices
        {
            public static class Unsafe
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int SizeOf<T>() => 99;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static ref T Add<T>(ref T source, int elementOffset) => ref source;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static TTo BitCast<TFrom, TTo>(TFrom source) where TFrom : struct where TTo : struct => default;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static ref TTo As<TFrom, TTo>(ref TFrom source) => throw new System.InvalidOperationException();
            }
        }

        namespace NetWasm.Correctness.NamesakeIntrinsic
        {
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    System.Math.Calls = 0;
                    var result = input switch
                    {
                        0 => (int)System.Math.Sqrt(input + 15) * 10,
                        1 => (int)System.MathF.Abs(-5f - input),
                        2 => System.Numerics.BitOperations.PopCount((uint)(input + 20)),
                        3 => (int)System.BitConverter.DoubleToInt64Bits(input + 4.0),
                        4 => System.Runtime.CompilerServices.Unsafe.SizeOf<long>() + input,
                        5 => Reduced(input),
                        6 => Walked(input),
                        7 => System.Runtime.CompilerServices.Unsafe.BitCast<float, int>(input * 0.5f),
                        8 => Viewed(input),
                        9 => System.MemoryExtensions.SequenceEqual<byte>("abc"u8, "abd"u8) ? 1 : 2,
                        10 => Moved(input),
                        11 => Laned(input),
                        12 => Scaled(input),
                        13 => Sized(input),
                        _ => throw new System.ArgumentOutOfRangeException(nameof(input)),
                    };
                    return result * 100 + System.Math.Calls;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Reduced(int input)
                {
                    var values = new int[64];
                    for (var i = 0; i < values.Length; i++) values[i] = (i * 37 + input) % 101;
                    var best = int.MinValue;
                    for (var i = 0; i < values.Length; i++) best = System.Math.Max(best, values[i]);
                    return best;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Walked(int input)
                {
                    var source = new int[64];
                    var target = new int[64];
                    for (var i = 0; i < source.Length; i++) source[i] = i + input;
                    ref var from = ref source[0];
                    ref var to = ref target[0];
                    for (var i = 0; i < source.Length; i++)
                    {
                        System.Runtime.CompilerServices.Unsafe.Add(ref to, i) = System.Runtime.CompilerServices.Unsafe.Add(ref from, i) * 2;
                    }
                    var sum = 0;
                    foreach (var value in target) sum = sum * 31 + value;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Viewed(int input)
                {
                    long wide = input + 0x1_0000_0005L;
                    try
                    {
                        return System.Runtime.CompilerServices.Unsafe.As<long, int>(ref wide);
                    }
                    catch (System.InvalidOperationException)
                    {
                        return -7;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Moved(int input)
                {
                    var source = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
                    var target = new byte[8];
                    System.SpanHelpers.Memmove(ref target[0], ref source[0], 8);
                    return target[3] + input;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Laned(int input)
                {
                    var vector = System.Runtime.Intrinsics.Vector128.Create(input + 3);
                    return System.Runtime.Intrinsics.Vector128.GetElement(vector, 0) * 10 + System.Runtime.Intrinsics.Vector128.GetElement(vector, 1) +
                        (int)(vector.Third * 100 + vector.Fourth * 1000);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Sized(int input)
                {
                    var items = new System.Runtime.Intrinsics.Vector128<int>[3 + input % 2];
                    return System.Runtime.InteropServices.MemoryMarshal.AsBytes(new System.Span<System.Runtime.Intrinsics.Vector128<int>>(items)).Length;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Scaled(int input)
                {
                    var source = new int[64];
                    var target = new int[64];
                    for (var i = 0; i < source.Length; i++) source[i] = i * 3 + input;
                    for (var i = 0; i < source.Length; i++) target[i] = source[i] * 5 + 1;
                    var sum = 0;
                    foreach (var value in target) sum = sum * 31 + value;
                    return sum;
                }

                public static int Trace() => 0;
            }
        }
        """;
}

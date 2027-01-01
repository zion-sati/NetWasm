// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Saturating and reordering vector operations against desktop .NET at every level: NarrowWithSaturation, AddSaturate and
// SubtractSaturate of every pair of edge values of every element type, Reverse, Indices, CreateSequence and Sum.
// Vector<T> follows the host's width on desktop, so its results are read at lanes every width has.
public sealed class SimdVectorSaturationCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void SaturatingVectorsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "SimdVectorSaturationCorpus",
            "NetWasm.Correctness.SimdVectorSaturation",
            Source,
            [.. Enumerable.Range(0, 20)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        using System.Numerics;
        using System.Runtime.Intrinsics;

        namespace NetWasm.Correctness.SimdVectorSaturation;

        public static class EntryPoint
        {
            private static readonly sbyte[] SBytes = [0, 1, -1, 2, 63, 64, -64, -65, 126, sbyte.MaxValue, sbyte.MinValue, -127, 100, -100, 27, -28];
            private static readonly byte[] Bytes = [0, 1, 2, 127, 128, 129, 254, 255, 100, 155, 156, 200, 55, 56, 64, 192];
            private static readonly short[] Shorts = [0, 1, -1, 127, 128, -128, -129, 255, 256, short.MaxValue, short.MinValue, 16384, -16384, -16385, 32766, -32767];
            private static readonly ushort[] UShorts = [0, 1, 127, 128, 254, 255, 256, 0x7FFF, 0x8000, 0x8001, 0xFF00, 0xFFFE, 0xFFFF, 0x80FF, 0x00FF, 0x0100];
            private static readonly int[] Ints = [0, 1, -1, 32767, 32768, -32768, -32769, 65535, 65536, int.MaxValue, int.MinValue, 1 << 30, -(1 << 30), int.MaxValue - 1, int.MinValue + 1, 0x12345678];
            private static readonly uint[] UInts = [0, 1, 32767, 32768, 65534, 65535, 65536, 0x7FFFFFFF, 0x80000000, 0x80000001, 0xFFFF0000, 0xFFFFFFFE, uint.MaxValue, 0x8000FFFF, 0x12345678, 0xEDCBA987];
            private static readonly long[] Longs = [0, 1, -1, int.MaxValue, 1L + int.MaxValue, int.MinValue, -1L + int.MinValue, uint.MaxValue, 1L << 32, -(1L << 32), long.MaxValue, long.MinValue, 1L << 62, -(1L << 62) - 1, 0x7FFFFFFF80000000, -0x7FFFFFFF00000001];
            private static readonly ulong[] ULongs = [0, 1, int.MaxValue, 0x80000000, uint.MaxValue, 1UL << 32, 0x7FFFFFFFFFFFFFFF, 1UL << 63, (1UL << 63) + 1, ulong.MaxValue, ulong.MaxValue - 1, 0xFFFFFFFF00000000, 0xFFFFFFFE00000001, 0x8000000000000001, 0x0000000100000000, 0x123456789ABCDEF0];
            private static readonly float[] Singles = [0f, -0f, 1.5f, -2.25f, float.MaxValue, float.MinValue, float.PositiveInfinity, float.NegativeInfinity, float.NaN, float.Epsilon, 1e30f, -1e30f, 3f, 7f, 0.1f, -0.1f];
            private static readonly double[] Doubles = [0, -0.0, 1.5, -2.25, float.MaxValue, 1e39, -1e39, 3.4028235677973366e38, double.MaxValue, double.MinValue, double.PositiveInfinity, double.NegativeInfinity, double.NaN, 1e-46, double.Epsilon, 0.1];

            public static int Run(int input) => input switch
            {
                0 => Arithmetic(SBytes), 1 => Arithmetic(Bytes), 2 => Arithmetic(Shorts), 3 => Arithmetic(UShorts),
                4 => Arithmetic(Ints), 5 => Arithmetic(UInts), 6 => Arithmetic(Longs), 7 => Arithmetic(ULongs),
                8 => Arithmetic(Singles), 9 => Arithmetic(Doubles),
                10 => Narrow(Shorts, Vector128.NarrowWithSaturation, Vector.NarrowWithSaturation),
                11 => Narrow(UShorts, Vector128.NarrowWithSaturation, Vector.NarrowWithSaturation),
                12 => Narrow(Ints, Vector128.NarrowWithSaturation, Vector.NarrowWithSaturation),
                13 => Narrow(UInts, Vector128.NarrowWithSaturation, Vector.NarrowWithSaturation),
                14 => Narrow(Longs, Vector128.NarrowWithSaturation, Vector.NarrowWithSaturation),
                15 => Narrow(ULongs, Vector128.NarrowWithSaturation, Vector.NarrowWithSaturation),
                16 => Narrow(Doubles, Vector128.NarrowWithSaturation, Vector.NarrowWithSaturation),
                17 => Native(nint.MaxValue, nint.MinValue, (nint)5) * 3 + Native(nuint.MaxValue, nuint.MinValue, (nuint)5),
                18 => Unsupported(static () => Vector128<char>.Indices) + 2 * Unsupported(static () => Vector128.Reverse(default(Vector128<bool>))) +
                    4 * Unsupported(static () => Vector128.AddSaturate(default(Vector128<char>), default)),
                _ => Constant(),
            };

            // Every value meets every other in some lane, in both orders.
            private static int Arithmetic<T>(T[] values) where T : INumber<T>
            {
                var hash = 17;
                for (var offset = 0; offset < values.Length; offset++)
                {
                    for (var first = 0; first < values.Length; first += Vector128<T>.Count)
                    {
                        var left = At(values, first);
                        var right = At(values, first + offset);
                        hash = Add(Add(hash, Vector128.AddSaturate(left, right)), Vector128.SubtractSaturate(left, right));
                        hash = Add(Add(hash, Vector128.Reverse(left)), Vector128.Sum(left));
                    }
                    var wide = Vector.AddSaturate(new Vector<T>(values[offset]), new Vector<T>(values[^1]));
                    var less = Vector.SubtractSaturate(new Vector<T>(values[^1]), new Vector<T>(values[offset]));
                    hash = Add(Add(Add(hash, wide[0]), Last(less)), Last(Vector.Reverse(Vector<T>.Indices)));
                }
                hash = Add(Add(hash, Vector128<T>.Indices), Vector128.CreateSequence(values[2], T.One + T.One));
                return Add(Add(hash, Vector<T>.Indices[1]), Vector128.Dot(Vector128<T>.Indices, Vector128<T>.Indices + Vector128<T>.One));
            }

            private static int Narrow<TWide, TNarrow>(TWide[] values,
                Func<Vector128<TWide>, Vector128<TWide>, Vector128<TNarrow>> narrow,
                Func<Vector<TWide>, Vector<TWide>, Vector<TNarrow>> narrowWide)
                where TWide : INumber<TWide> where TNarrow : INumber<TNarrow>
            {
                var hash = 17;
                for (var first = 0; first < values.Length; first++)
                {
                    hash = Add(hash, narrow(At(values, first), At(values, first + 5)));
                    var wide = narrowWide(new Vector<TWide>(values[first]), new Vector<TWide>(values[^(first + 1)]));
                    hash = Add(Add(hash, wide[0]), Last(wide));
                }
                return hash;
            }

            // A native integer's range is the target's, so the limits are compared here.
            private static int Native<T>(T maximum, T minimum, T some) where T : INumber<T>
            {
                var top = Vector128.Create(maximum);
                var bottom = Vector128.Create(minimum);
                var step = Vector128.Create(some);
                return (Vector128.AddSaturate(top, step) == top ? 1 : 0) + (Vector128.SubtractSaturate(bottom, step) == bottom ? 2 : 0) +
                    (Vector128.AddSaturate(bottom, step) == Vector128.Create(minimum + some) ? 4 : 0) +
                    (Vector128.SubtractSaturate(top, step) == Vector128.Create(maximum - some) ? 8 : 0) +
                    (Vector128<T>.Indices[1] == T.One ? 16 : 0) +
                    (Vector128.Reverse(Vector128<T>.Indices)[0] == T.CreateChecked(Vector128<T>.Count - 1) ? 32 : 0);
            }

            private static int Unsupported<T>(Func<T> operation)
            {
                try
                {
                    operation();
                    return 0;
                }
                catch (NotSupportedException)
                {
                    return 1;
                }
            }

            // Operands the compiler knows.
            private static int Constant()
            {
                var hash = Add(17, Vector128.NarrowWithSaturation(Vector128.Create((ushort)0x8000), Vector128.Create((ushort)254)));
                hash = Add(hash, Vector128.NarrowWithSaturation(Vector128.Create(0xFFFF8000u), Vector128.Create(65534u)));
                hash = Add(hash, Vector128.AddSaturate(Vector128.Create((byte)250), Vector128.Create((byte)10)));
                hash = Add(hash, Vector128.SubtractSaturate(Vector128.Create(int.MinValue), Vector128<int>.One));
                hash = Add(hash, Vector128.Reverse(Vector128.Create(1, 2, 3, 4)));
                return Add(hash, Vector128<short>.Indices * 3);
            }

            private static T Last<T>(Vector<T> vector) => vector[Vector<T>.Count - 1];

            private static Vector128<T> At<T>(T[] values, int first)
            {
                var lanes = new T[Vector128<T>.Count];
                for (var lane = 0; lane < lanes.Length; lane++) lanes[lane] = values[(first + lane) % values.Length];
                return Vector128.Create<T>(lanes);
            }

            private static int Add<T>(int hash, Vector128<T> vector) where T : INumber<T>
            {
                for (var lane = 0; lane < Vector128<T>.Count; lane++) hash = Add(hash, vector[lane]);
                return hash;
            }

            // Bits distinguish -0 from +0; NaN payloads are not portable.
            private static int Add<T>(int hash, T value) where T : INumber<T> => unchecked(hash * 31 + value switch
            {
                float single => float.IsNaN(single) ? 1 : BitConverter.SingleToInt32Bits(single),
                double wide => double.IsNaN(wide) ? 1 : BitConverter.DoubleToInt64Bits(wide).GetHashCode(),
                _ => value.GetHashCode(),
            });

            public static int Trace() => 0;
        }
        """;
}

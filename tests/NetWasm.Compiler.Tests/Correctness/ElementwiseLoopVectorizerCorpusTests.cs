// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// A counted loop that only stores lane-wise expressions of elements at the
// counter runs as Vector128 operations ahead of the loop when every access is in
// bounds. Integer, unsigned, long, float and double elements, the counter's own
// value, constants and invariants, pure Math functions, every remainder length,
// in-place updates and a stencil, whose pure Math call of values the loop does
// not change is computed once ahead of it, match desktop, and so do the loops the vector
// form must not change: one array read at another offset than it is written
// (here the same array twice), loops that leave their arrays or meet a null array
// part way, which a catch observes, and a counter copy read after the loop.
// Folds of such expressions into integer locals, beside stores or alone, run as
// vectors too, a fold of the array the loop writes among them, and so does a
// foreach copy of an element read after the loop; a floating fold, which is not associative,
// and a loop that only folds longs, which the unroller runs faster, stay one
// iteration at a time. Loops that walk a reference over
// n elements, as StrengthReduction's strength-reduced loops do, fold as
// vectors too, from an array's first element, its middle or a span, with an
// element copy read after the loop. Folds of a span's elements, read through its
// indexer, run as vectors under one entry check of the indexer's: a foreach, an
// element and the next one, a slice and an element copy read after the loop, and
// reads through Unsafe.Add of the counter as an int or a native int, including
// below the reference; a loop past the span's end or from before its start
// throws where desktop's does, and an array store of a span's element that reads
// what an earlier iteration stored runs one iteration at a time
// (SpanStoreVectorizationCorpusTests has the stores through spans).
public sealed class ElementwiseLoopVectorizerCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.ElementwiseLoops;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 21; size++)
                {
                    hash = Mix(hash, input switch
                    {
                        0 => Counters(size),
                        1 => Integers(Ints(size, 3), Ints(size, 7), size),
                        2 => Unsigned(UInts(size)),
                        3 => (int)Longs(Longs(size, 5), Longs(size, 11)),
                        4 => Floats(Floats(size, 0.5f), Floats(size, 1.25f)),
                        5 => Stencil(Doubles(size + 2, 0.75), size + 2),
                        6 => StencilInPlace(Doubles(size + 2, 0.75), size + 2),
                        7 => InPlace(Ints(size, 13)),
                        8 => PastTheEnd(Ints(size, 1)),
                        9 => NullArray(size),
                        10 => LateStart(Ints(size + 6, 2), 5),
                        11 => Bounded(),
                        12 => CopyAfterLoop(Ints(size, 4)),
                        14 => Shapes(Ints(size, 5), Floats(size, 2.5f), Doubles(size, 1.5), size + 1),
                        15 => Folds(Ints(size, 3), Ints(size, 7)),
                        16 => (int)LongFolds(Longs(size, 5), Longs(size, 11)),
                        17 => FoldAndStore(Ints(size, 3)),
                        18 => FoldReadsWritten(Ints(size, 3)),
                        19 => ElementCopy(Ints(size, 9)),
                        20 => (int)FloatFold(Floats(size, 0.5f)),
                        21 => WalkInts(Ints(size, 3)),
                        22 => (int)WalkLongs(Longs(size, 5)),
                        23 => WalkCopy(Ints(size, 9)),
                        24 => WalkFromMiddle(Ints(size + 3, 2)),
                        25 => WalkSpan(Ints(size, 7)),
                        26 => SpanSum(Ints(size, 3)),
                        27 => SpanNeighbors(Ints(size, 5)),
                        28 => SpanSlice(Ints(size + 3, 7)),
                        29 => SpanCopy(Ints(size, 9)),
                        30 => SpanPastTheEnd(Ints(size, 2), size + size % 3 / 2),
                        31 => SpanBeforeTheStart(Ints(size, 2), size % 2 - 1),
                        32 => UnsafeInts(Ints(size + 3, 3)),
                        33 => UnsafeNativeInts(Ints(size + 3, 5)),
                        34 => SpanRecurrence(Ints(size, 3)),
                        _ => Offsets(Ints(size + 4, 9), Ints(size + 4, 2), size),
                    });
                }
                return hash;
            }

            // AddArray's shape: several arrays from the counter's value.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counters(int size)
            {
                var a = new int[size + 1];
                var b = new int[size + 1];
                var c = new int[size + 1];
                int j, k, l;
                for (j = 0; j < a.Length; j++)
                {
                    a[j] = 70000 + j;
                    k = j;
                    b[k] = a[j] + k + k;
                    l = j;
                    c[l] = b[k] + l * 3 - (j << 2);
                }
                for (j = 0; j < a.Length; j++)
                {
                    k = j;
                    l = j;
                    a[j] = a[j] + b[k] + c[l] - b[k - j + l];
                }
                return Sum(a) * 7 + Sum(b) * 3 + Sum(c);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Integers(int[] a, int[] b, int factor)
            {
                var c = new int[a.Length];
                for (var i = 0; i < c.Length; i++) c[i] = (a[i] + b[i] * 3 - (a[i] >> 2)) ^ factor | (b[i] & 0x55);
                for (var i = 0; i < c.Length; i++) c[i] = -c[i] + ~a[i] * factor;
                return Sum(c);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Unsigned(uint[] a)
            {
                var c = new uint[a.Length];
                for (var i = 0; i < c.Length; i++) c[i] = (a[i] >> 3) + (a[i] << 5) * 3u;
                var hash = 0;
                foreach (var value in c) hash = hash * 31 + (int)value;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Longs(long[] a, long[] b)
            {
                var c = new long[a.Length];
                for (var i = 0; i < c.Length; i++) c[i] = a[i] * b[i] + 7L - (b[i] >> 1);
                long total = 0;
                foreach (var value in c) total = total * 31 + value;
                return total ^ (total >> 32);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Floats(float[] a, float[] b)
            {
                var c = new float[a.Length];
                var scale = a.Length + 0.25f;
                for (var i = 0; i < c.Length; i++) c[i] = a[i] * scale + b[i] / 2f - -a[i];
                var hash = 0;
                foreach (var value in c) hash = hash * 31 + BitConverter.SingleToInt32Bits(value);
                return hash;
            }

            // Burgers' update: the stencil reads un at -1, 0 and +1, and the
            // power of values the loop does not change is computed once.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Stencil(double[] un, int nx)
            {
                var u = new double[nx];
                double dt = 0.01, dx = 0.5, nu = 0.07;
                for (var i = 1; i < nx - 1; i++)
                {
                    u[i] = un[i] - un[i] * dt / dx * (un[i] - un[i - 1]) + Math.Pow(nu * dt / dx, 2.0) *
                        (un[i + 1] - 2 * un[i] + un[i - 1]);
                }
                return Hash(u);
            }

            // The same stencil with one array as both: each iteration reads the
            // element the one before wrote, so the vector loop must not run.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StencilInPlace(double[] u, int nx) => StencilInto(u, u, nx);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StencilInto(double[] u, double[] un, int nx)
            {
                for (var i = 1; i < nx - 1; i++) u[i] = un[i] * 0.5 + (un[i + 1] + un[i - 1]) * 0.25;
                return Hash(u);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InPlace(int[] a)
            {
                for (var i = 0; i < a.Length; i++) a[i] = a[i] * 2 + i;
                return Sum(a);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastTheEnd(int[] a)
            {
                var b = new int[a.Length + 3];
                var i = 0;
                try
                {
                    for (i = 0; i < a.Length + 2; i++) b[i] = a[i] + 1;
                }
                catch (IndexOutOfRangeException)
                {
                    return Sum(b) * 100 + i;
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NullArray(int size)
            {
                int[]? a = size % 3 == 0 ? null : Ints(size, 6);
                var b = new int[size];
                var i = 0;
                try
                {
                    for (i = 0; i < size; i++) b[i] = a![i] * 3;
                }
                catch (NullReferenceException)
                {
                    return 1000 + i;
                }
                return Sum(b);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LateStart(int[] a, int start)
            {
                var b = new int[a.Length];
                for (var i = start; i < a.Length; i++) b[i] = a[i] - start;
                return Sum(b);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Bounded()
            {
                var a = new int[40];
                for (var i = 0; i <= 37; i++) a[i] = i * i;
                return Sum(a);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CopyAfterLoop(int[] a)
            {
                var b = new int[a.Length];
                var k = -5;
                for (var i = 0; i < a.Length; i++)
                {
                    k = i + 2;
                    b[i] = a[i] + k;
                }
                return Sum(b) * 10 + k;
            }

            // Constants and values the loop does not change that inlining leaves in
            // it: negated and complemented constants, bitwise constants, a negated
            // and a shifted argument and conversions of it, a pure Math call three
            // helpers deep, a scaled counter copy read after the loop, and a switch
            // ahead of the loops.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Shapes(int[] a, float[] f, double[] d, int n)
            {
                var bias = (n % 4) switch { 0 => 1, 1 => 3, 2 => 5, _ => 7 };
                var c = new int[a.Length];
                var g = new float[f.Length];
                var e = new double[d.Length];
                var k = -1;
                for (var i = 0; i < c.Length; i++)
                {
                    k = i * 3 + 1;
                    c[i] = a[i] * -Five() + ~Five() + (-n) + (n << 3) + (a[i] & (Mask() | 0x0F0F)) +
                        (Mask() ^ 0xFF) + (Mask() & 0x3C) + k + bias;
                }
                for (var i = 0; i < g.Length; i++) g[i] = f[i] * (float)n - (float)bias;
                for (var i = 0; i < e.Length; i++) e[i] = d[i] * Root(n) + (double)n;
                var hash = Sum(c) * 31 + k;
                foreach (var value in g) hash = hash * 31 + BitConverter.SingleToInt32Bits(value);
                return hash * 31 + Hash(e);
            }

            private static int Five() => 5;

            private static int Mask() => 0xF0F0;

            private static double Root(int n) => Rooted(n) + 1.0;

            private static double Rooted(int n) => SquareRoot(n) * 2.0;

            private static double SquareRoot(int n) => Math.Sqrt(n);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Offsets(int[] a, int[] b, int size)
            {
                var c = new int[size + 4];
                for (var i = 2; i < size + 2; i++) c[i + 1] = a[i - 2] + b[i + 2] - a[i];
                return Sum(c);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Folds(int[] p, int[] q)
            {
                int sum = 0, x = 11, o = 0, a = -1;
                for (var i = 0; i < p.Length; i++)
                {
                    sum += p[i] * q[i];
                    x ^= p[i] + 5;
                    o = (q[i] >> 3) | o;
                    a &= p[i] | 0x100;
                }
                return Mix(Mix(Mix(sum, x), o), a);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LongFolds(long[] p, long[] q)
            {
                var sum = 7L;
                for (var i = 0; i < p.Length; i++) sum += p[i] * q[i] - 1L;
                return sum ^ (sum >> 32);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FoldAndStore(int[] p)
            {
                var r = new int[p.Length];
                var sum = 3;
                for (var i = 0; i < p.Length; i++)
                {
                    r[i] = p[i] * 2;
                    sum += p[i] + 1;
                }
                return Mix(Sum(r), sum);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FoldReadsWritten(int[] p)
            {
                var sum = 0;
                for (var i = 0; i < p.Length; i++)
                {
                    p[i] = p[i] + 1;
                    sum += p[i] * 3;
                }
                return Mix(Sum(p), sum);
            }

            // StrengthReduction's shape: foreach copies each element.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ElementCopy(int[] values)
            {
                int result = 0, s = -5;
                for (var i = 0; i < values.Length; i++)
                {
                    s = values[i];
                    result += s | 1;
                }
                return Mix(result, s);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float FloatFold(float[] values)
            {
                var sum = 0.1f;
                for (var i = 0; i < values.Length; i++) sum += values[i] * 3.5f;
                return sum * 1000f;
            }

            // StrengthReduction's SumIntsStrengthReducedWithArray.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WalkInts(int[] input)
            {
                var result = 0;
                var length = (uint)input.Length;
                if (length > 0)
                {
                    ref var p = ref input[0];
                    do
                    {
                        result += p | 1;
                        p = ref Unsafe.Add(ref p, 1);
                        length--;
                    } while (length != 0);
                }
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long WalkLongs(long[] input)
            {
                long sum = 5, mask = -1;
                var length = (uint)input.Length;
                if (length > 0)
                {
                    ref var p = ref input[0];
                    do
                    {
                        length--;
                        sum += (p ^ 3L) * 7L;
                        mask &= p | 0x10L;
                        p = ref Unsafe.Add(ref p, 1);
                    } while (length != 0);
                }
                return sum ^ mask;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WalkCopy(int[] input)
            {
                int result = 0, s = -3;
                var length = input.Length;
                if (length > 0)
                {
                    ref var p = ref input[0];
                    do
                    {
                        s = p;
                        result ^= s & 0xFF;
                        p = ref Unsafe.Add(ref p, 1);
                        length--;
                    } while (length != 0);
                }
                return Mix(result, s);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WalkFromMiddle(int[] input)
            {
                var result = 1;
                var length = (uint)(input.Length - 3);
                if (length > 0)
                {
                    ref var p = ref input[3];
                    do
                    {
                        result += p << 2;
                        p = ref Unsafe.Add(ref p, 1);
                        length--;
                    } while (length != 0);
                }
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WalkSpan(ReadOnlySpan<int> input)
            {
                var result = 0;
                var length = (uint)input.Length;
                if (length > 0)
                {
                    ref var p = ref MemoryMarshal.GetReference(input);
                    do
                    {
                        result += p - 9;
                        p = ref Unsafe.Add(ref p, 1);
                        length--;
                    } while (length != 0);
                }
                return result;
            }

            // SumIntsSpan's shape.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanSum(ReadOnlySpan<int> input)
            {
                var result = 0;
                foreach (var value in input) result += value | 1;
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanNeighbors(ReadOnlySpan<int> input)
            {
                var result = 0;
                for (var i = 0; i < input.Length - 1; i++) result ^= input[i] - (input[i + 1] << 1);
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanSlice(int[] input)
            {
                var span = input.AsSpan(3);
                var result = 0;
                for (var i = 0; i < span.Length; i++) result += span[i] & 0x7FFF;
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanCopy(ReadOnlySpan<int> input)
            {
                int result = 0, last = -1;
                foreach (var value in input)
                {
                    last = value;
                    result += value ^ 3;
                }
                return result * 31 + last;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanPastTheEnd(ReadOnlySpan<int> input, int count)
            {
                var result = 0;
                try
                {
                    for (var i = 0; i < count; i++) result += input[i] ^ 5;
                    return result;
                }
                catch (IndexOutOfRangeException)
                {
                    return -count;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanBeforeTheStart(ReadOnlySpan<int> input, int start)
            {
                var result = 0;
                try
                {
                    for (var i = start; i < input.Length; i++) result += input[i] ^ 5;
                    return result;
                }
                catch (IndexOutOfRangeException)
                {
                    return -1000 - input.Length;
                }
            }

            // From the third element, read two below it: the index is -2 at first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnsafeInts(int[] input)
            {
                ref var third = ref input[2];
                var result = 0;
                for (var i = 0; i < input.Length - 2; i++) result += Unsafe.Add(ref third, i - 2) | 3;
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnsafeNativeInts(int[] input)
            {
                ref var third = ref input[2];
                var result = 0;
                for (var i = 0; i < input.Length - 2; i++) result += Unsafe.Add(ref third, (nint)(i - 2)) ^ 3;
                return result;
            }

            // Each store feeds the next iteration's read.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanRecurrence(int[] values)
            {
                ReadOnlySpan<int> span = values;
                for (var i = 0; i < values.Length - 1; i++) values[i + 1] = span[i] + 1;
                return Sum(values);
            }

            private static int Sum(int[] values)
            {
                var total = 0;
                foreach (var value in values) total = total * 31 + value;
                return total;
            }

            private static int Hash(double[] values)
            {
                var hash = 0L;
                foreach (var value in values) hash = hash * 31 + BitConverter.DoubleToInt64Bits(value);
                return (int)(hash ^ (hash >> 32));
            }

            private static int[] Ints(int size, int seed)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * seed * 7919 - 1000;
                return data;
            }

            private static uint[] UInts(int size)
            {
                var data = new uint[size];
                for (var index = 0; index < size; index++) data[index] = (uint)index * 2654435761u;
                return data;
            }

            private static long[] Longs(int size, long seed)
            {
                var data = new long[size];
                for (var index = 0; index < size; index++) data[index] = index * seed * 0x9E3779B97F4A7C1L;
                return data;
            }

            private static float[] Floats(int size, float seed)
            {
                var data = new float[size];
                for (var index = 0; index < size; index++) data[index] = index * seed - 3.5f;
                return data;
            }

            private static double[] Doubles(int size, double seed)
            {
                var data = new double[size];
                for (var index = 0; index < size; index++) data[index] = index * 37 % 11 * seed - 1.5;
                return data;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void ElementwiseLoopsMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new(
            "ElementwiseLoopVectorizerCorpus",
            "NetWasm.Correctness.ElementwiseLoops",
            Source,
            [.. Enumerable.Range(0, 35)])
        {
            Optimization = FinalWasmOptimization.O3,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EveryElementwiseLoopRunsAsVectorsAtO3(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ElementwiseLoops" + target, Source);

        var vectorized = Compile(assets, assembly, target, null);
        var scalar = Compile(assets, assembly, target,
            new WasmOptimizationOverrides(LoopVectorization: ManagedLoopVectorization.Disabled));

        // The loops above, and the input generators whose elements are integer
        // expressions of the counter.
        string[] loops =
        [
            "Bounded", "CopyAfterLoop", "Counters", "ElementCopy", "Floats", "FoldAndStore",
            "FoldReadsWritten", "Folds", "InPlace", "Integers",
            "Ints", "LateStart", "Longs", "NullArray", "Offsets", "PastTheEnd", "Shapes", "SpanBeforeTheStart", "SpanCopy",
            "SpanNeighbors", "SpanPastTheEnd", "SpanRecurrence", "SpanSlice", "SpanSum", "Stencil", "StencilInto", "UInts", "UnsafeInts",
            "UnsafeNativeInts", "Unsigned", "WalkCopy", "WalkFromMiddle", "WalkInts", "WalkLongs", "WalkSpan",
        ];
        var actual = string.Join(", ", Vectorized(vectorized));
        Assert.True(string.Join(", ", loops) == actual, "vectorized: " + actual);
        Assert.Empty(Vectorized(scalar));
        foreach (var input in (int[])[0, 5, 6, 8, 14, 15, 18, 19, 21, 23, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34])
        {
            Assert.Equal(
                CompilerTestSupport.ExecuteWithStandardWasiNode(scalar.ApplicationModule, assets.Directory, input, target, scalar.StaticDataEnd),
                CompilerTestSupport.ExecuteWithStandardWasiNode(vectorized.ApplicationModule, assets.Directory, input, target, vectorized.StaticDataEnd));
        }
    }

    // The EntryPoint methods that store a Vector128 into an array, or load one to fold.
    private static string[] Vectorized(CompilationResult result) =>
        [.. result.Program.Methods.Values
            .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.ElementwiseLoops.EntryPoint" &&
                method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                {
                    Value:
                    {
                        DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128",
                        Definition.Name: "StoreUnsafe" or "Sum" or "GetElement",
                    },
                }))
            .Select(static method => method.Method.Definition.Name)
            .Order(StringComparer.Ordinal)];

    private static CompilationResult Compile(TestAssets assets, string assembly, WasmTarget target,
        WasmOptimizationOverrides? overrides) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.ElementwiseLoops.EntryPoint", "Run", [],
            Target: target, Optimization: FinalWasmOptimization.O3, OptimizationOverrides: overrides));
}

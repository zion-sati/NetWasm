// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop that stores to one place and loads it again keeps the value in a register at every level above O0. Another store that meets
// the place, by the same array under another name, a span or a pointer over its bytes in another width, sees and changes
// what the loop reads next; an exception in the middle of a step leaves memory as the steps before it did; and a loop of
// no steps, or whose access is behind a test that never holds, neither throws nor traps, whatever its index is.
public sealed class HeldLoopValueCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AHeldValueIsWhatMemoryHolds(FinalWasmOptimization optimization) =>
        runner.Run(new("HeldLoopValueCorpus", "NetWasm.Correctness.HeldLoopValue", Source, [.. Enumerable.Range(0, 52)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
            using System;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            namespace NetWasm.Correctness.HeldLoopValue;

            public struct Counters
            {
                public int A;
                public int B;
                public long L;
            }

            public sealed class Sums
            {
                public int I;
                public long L;
                public float F;
                public double D;
                public short S;
                public Counters C;
                public object? Last;
                public static int Shared;
                public static double SharedDouble;
            }

            public static class EntryPoint
            {
                public static int Trace() => 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Multiply(double[,] c, double[,] a, double[,] b, int n)
                {
                    for (var i = 0; i < n; i++)
                        for (var j = 0; j < n; j++)
                        {
                            c[i, j] = 0;
                            for (var k = 0; k < n; k++) c[i, j] += a[i, k] * b[k, j];
                        }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void AddTo(int[] c, int at, int[] a, int steps)
                {
                    for (var i = 0; i < steps; i++) c[at] += a[i];
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void AddAtRemainder(int[] c, int at, int n, int[] a, int steps)
                {
                    for (var i = 0; i < steps; i++) c[at % n] += a[i];
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void AddAtQuotient(int[] c, int at, int n, int[] a, int steps)
                {
                    for (var i = 0; i < steps; i++) c[at / n] += a[i];
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int AddWhen(int[] c, int at, int[] a, int steps, int never)
                {
                    var seen = 0;
                    for (var i = 0; i < steps; i++)
                    {
                        if (a[i] == never) c[at] += a[i];
                        seen += a[i];
                    }
                    return seen;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void AddBehind(int[] a, int i, int steps)
                {
                    for (var k = 0; k < steps; k++)
                    {
                        a[i - 2] += k;
                        a[i - 1] += a[i - 2];
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void WriteBytes(int[] c, Span<byte> bytes, int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        c[1] += 1000003;
                        bytes[i] = (byte)(i * 41);
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long WriteOwnBytes(ref long sum, int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        sum += 0x0101010101L;
                        Unsafe.Add(ref Unsafe.As<long, byte>(ref sum), 3) = (byte)i;
                        sum ^= 77;
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ReadOwnBytes(ref int sum, int steps)
                {
                    var seen = 0;
                    for (var i = 0; i < steps; i++)
                    {
                        sum += 70001;
                        seen = seen * 3 + Unsafe.As<int, short>(ref sum) + Unsafe.Add(ref Unsafe.As<int, byte>(ref sum), 2);
                    }
                    return seen;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static float AsAnotherType(ref float sum, int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        sum += 1.5f;
                        Unsafe.As<float, int>(ref sum) ^= 1 << (i & 15);
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ThroughTwo(ref int first, ref int second, int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        first += second + 1;
                        second += first;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DivideEach(Sums o, int[] a, int by, int steps)
                {
                    for (var i = 0; i < steps; i++) o.I += 1000 / (a[i] - by);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Fields(Sums o, int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        o.I += i;
                        o.L -= o.I;
                        o.F = -o.F;
                        o.D = o.D * 1.5 + 0.25;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void StructFields(Sums o, int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        o.C.A += i;
                        o.C.B ^= o.C.A;
                        o.C.L += o.C.B;
                        o.S += 9000;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Statics(int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        if ((i & 3) != 1) Sums.Shared += i;
                        Sums.SharedDouble += Sums.Shared;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int References(Sums o, object?[] items, int steps)
                {
                    var changes = 0;
                    for (var i = 0; i < steps; i++)
                    {
                        if (!ReferenceEquals(o.Last, items[i])) changes++;
                        o.Last = items[i];
                    }
                    return changes;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void LeaveEarly(int[] c, int at, int[] a, int stop)
                {
                    for (var i = 0; i < a.Length; i++)
                    {
                        c[at] += a[i];
                        if (c[at] > stop) return;
                        c[at] ^= 1;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static unsafe void ThroughPointer(int* p, byte* q, int steps)
                {
                    for (var i = 0; i < steps; i++)
                    {
                        *p += 257;
                        q[i & 3]++;
                    }
                }

                private static int Hash(ReadOnlySpan<int> values)
                {
                    var hash = 17;
                    foreach (var value in values) hash = hash * 31 + value;
                    return hash;
                }

                // What the action throws, with the array it leaves.
                private static int Caught(int[] c, Action action)
                {
                    var kind = 0;
                    try
                    {
                        action();
                    }
                    catch (DivideByZeroException)
                    {
                        kind = 1;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        kind = 2;
                    }
                    catch (NullReferenceException)
                    {
                        kind = 3;
                    }
                    return Hash(c) * 7 + kind;
                }

                private static int[] Four() => [10, 20, 30, 40];

                private static int[] Steps() => [3, 1, 4, 1, 5, 9, 2, 6];

                private static double[,] Matrix(int n, int seed)
                {
                    var m = new double[n, n];
                    for (var i = 0; i < n; i++) for (var j = 0; j < n; j++) m[i, j] = (i * 7 + j * 3 + seed) % 11 - 4.5;
                    return m;
                }

                private static int Hash(double[,] m)
                {
                    var hash = 5L;
                    foreach (var value in m) hash = hash * 31 + BitConverter.DoubleToInt64Bits(value);
                    return (int)(hash ^ hash >> 32);
                }

                private static int Hash(Sums o) => HashCode(o.I, o.L, BitConverter.SingleToInt32Bits(o.F),
                    BitConverter.DoubleToInt64Bits(o.D), o.S, o.C.A, o.C.B, o.C.L);

                private static int HashCode(params long[] values)
                {
                    var hash = 3L;
                    foreach (var value in values) hash = hash * 1000003 + value;
                    return (int)(hash ^ hash >> 32);
                }

                public static unsafe int Run(int input)
                {
                    var c = Four();
                    var a = Steps();
                    var o = new Sums { I = 5, L = 6, F = 0f, D = 1, S = 7 };
                    switch (input)
                    {
                        case 0:
                        {
                            var product = new double[5, 5];
                            Multiply(product, Matrix(5, 1), Matrix(5, 2), 5);
                            return Hash(product);
                        }
                        case 1:
                        {
                            // The result is one of the factors.
                            var m = Matrix(4, 3);
                            Multiply(m, m, Matrix(4, 5), 4);
                            return Hash(m);
                        }
                        case 2:
                        {
                            var m = Matrix(4, 6);
                            Multiply(m, m, m, 4);
                            return Hash(m);
                        }
                        case 3: return Caught(c, () => AddTo(c, 2, a, 8));
                        case 4: return Caught(a, () => AddTo(a, 3, a, 8));
                        case 5: return Caught(c, () => AddTo(c, 4, a, 8));
                        case 6: return Caught(c, () => AddTo(c, 4, a, 0));
                        case 7: return Caught(c, () => AddTo(c, -1, a, 3));
                        case 8: return Caught(c, () => AddTo(c, int.MaxValue, a, 0));
                        case 9: return Caught(c, () => AddTo(c, int.MaxValue, a, 2));
                        case 10: return Caught(c, () => AddTo(null!, 0, a, 0));
                        case 11: return Caught(c, () => AddTo(null!, 0, a, 2));
                        case 12: return Caught(c, () => AddTo(c, 1, a, 9)); // a ends first
                        case 13: return Caught(c, () => AddTo(c, 1, null!, 0));
                        case 14: return Caught(c, () => AddTo(c, 1, null!, 1));
                        case 15: return Caught(c, () => AddAtRemainder(c, 7, 4, a, 8));
                        case 16: return Caught(c, () => AddAtRemainder(c, 7, 0, a, 0));
                        case 17: return Caught(c, () => AddAtRemainder(c, 7, 0, a, 3));
                        case 18: return Caught(c, () => AddAtQuotient(c, 7, 4, a, 8));
                        case 19: return Caught(c, () => AddAtQuotient(c, 7, 0, a, 0));
                        case 20: return Caught(c, () => AddAtQuotient(c, 7, 0, a, 3));
                        case 21: return Caught(c, () => c[0] = AddWhen(null!, 0, a, 8, -1));
                        case 22: return Caught(c, () => c[0] = AddWhen(c, 99, a, 8, -1));
                        case 23: return Caught(c, () => c[0] = AddWhen(c, int.MinValue, a, 8, -1));
                        case 24: return Caught(c, () => c[0] = AddWhen(c, 99, a, 8, 5));
                        case 25: return Caught(c, () => c[0] = AddWhen(c, 2, a, 8, 1));
                        case 26: return Caught(c, () => AddBehind(c, 3, 6));
                        case 27: return Caught(c, () => AddBehind(c, 2, 6));
                        case 28: return Caught(c, () => AddBehind(c, 1, 6));
                        case 29: return Caught(c, () => AddBehind(c, 1, 0));
                        case 30: return Caught(c, () => WriteBytes(c, MemoryMarshal.AsBytes(c.AsSpan()), 16));
                        case 31: return Caught(c, () => WriteBytes(c, MemoryMarshal.AsBytes(c.AsSpan(1, 1)), 5));
                        case 32: return HashCode(WriteOwnBytes(ref o.L, 9), o.L);
                        case 33: return HashCode(ReadOwnBytes(ref o.I, 9), o.I);
                        case 34: return HashCode(BitConverter.SingleToInt32Bits(AsAnotherType(ref o.F, 20)), BitConverter.SingleToInt32Bits(o.F));
                        case 35:
                            ThroughTwo(ref c[0], ref c[0], 5);
                            ThroughTwo(ref c[1], ref c[2], 5);
                            return Hash(c);
                        case 36: return Caught(c, () => DivideEach(o, a, 5, 8)) * 31 + o.I;
                        case 37: return Caught(c, () => DivideEach(o, a, 3, 8)) * 31 + o.I;
                        case 38: return Caught(c, () => DivideEach(o, a, 3, 0)) * 31 + o.I;
                        case 39:
                            Fields(o, 9); // the float ends as -0
                            return Hash(o);
                        case 40:
                            o.F = float.NaN;
                            o.D = double.NegativeInfinity;
                            Fields(o, 4);
                            return Hash(o);
                        case 41:
                            StructFields(o, 11);
                            return Hash(o);
                        case 42:
                            Statics(10);
                            Statics(0);
                            return HashCode(Sums.Shared, BitConverter.DoubleToInt64Bits(Sums.SharedDouble));
                        case 43:
                        {
                            var one = new object();
                            var changes = References(o, [one, one, null, "two", "two", o, o, one], 8);
                            GC.Collect();
                            return changes * 10 + (ReferenceEquals(o.Last, one) ? 1 : 0);
                        }
                        case 44: return Caught(c, () => LeaveEarly(c, 3, a, 49));
                        case 45: return Caught(c, () => LeaveEarly(c, 3, a, 1000));
                        case 46:
                        {
                            fixed (int* p = c)
                            {
                                ThroughPointer(p, (byte*)p, 300);
                                ThroughPointer(p + 1, (byte*)(p + 2), 300);
                            }
                            return Hash(c);
                        }
                        // The element would lie outside memory: a load of it in front of the loop would trap.
                        case 48: return Caught(c, () => c[0] = AddWhen(c, 0x20000000, a, 8, -1));
                        case 49: return Caught(c, () => c[0] = AddWhen(c, 0x20000000, a, 8, 5));
                        case 50: return Caught(c, () => AddTo(c, 0x20000000, a, 0));
                        case 51: return Caught(c, () => AddTo(c, 0x20000000, a, 2));
                        default:
                        {
                            // The handler reads what the steps before the exception stored, on each round of an outer loop.
                            var seen = 0;
                            for (var round = 0; round < 4; round++)
                            {
                                try
                                {
                                    AddTo(c, round, a, 7 + round);
                                }
                                catch (IndexOutOfRangeException)
                                {
                                    seen = seen * 7 + c[round];
                                }
                                finally
                                {
                                    seen += c[round & 1];
                                }
                            }
                            return seen;
                        }
                    }
                }
            }
            """;
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Counted loops whose element accesses a range test ahead of the loop covers: `<=` bounds below, at and past the end
// and up to int.MaxValue, a bound `n - 3` that wraps, counting down to a negative bound with >= and >, the counter read
// after the loop, a null array read only behind a test that never passes (and one that does), one array read and
// written under two names, the counter stepped before its access, a start from an argument, a bound or an array the
// loop changes, two arrays of different lengths, struct elements by address, a covariant array store that must still
// fail, nests (a start of the outer counter, `<=` inside), jagged rows with a null row, double, byte and char elements,
// a counter stepped twice, a long counter, and a read past a guard on the counter plus one that every array of two or
// more fails (and one behind it that none does), and elements read from the one before, the one after, both, and two
// back, which unrolled copies of the loop must still read at their own offsets, and guards on i + 3 <, i + 1 <= and i -
// 1 >=, whose bounds are not what follows the counter. Each case writes its arrays as it goes and is read again after
// it returns or throws, so the writes before an exception are compared too. Every size from 0 to 12 runs, and the
// results are desktop .NET 11's.
public sealed class ElementAccessVersioningCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ElementAccessVersioning;

        public struct Pair
        {
            public int X;
            public long Y;
        }

        public static class EntryPoint
        {
            private static int[] s_a = [];
            private static int[] s_b = [];
            private static Pair[] s_pairs = [];
            private static double[] s_doubles = [];
            private static byte[] s_bytes = [];
            private static char[] s_chars = [];
            private static int[]?[] s_rows = [];
            private static object?[] s_objects = [];
            private static int[] s_sink = [];

            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 12; size++)
                {
                    s_a = Ints(size, 3 + input);
                    s_b = Ints(size / 2 + 1, 5 + input);
                    s_pairs = new Pair[size];
                    s_doubles = new double[size];
                    s_bytes = new byte[size];
                    s_chars = new char[size];
                    s_rows = Rows(size);
                    s_objects = size % 3 == 0 ? new string[size] : new object[size];
                    int value;
                    try
                    {
                        value = Case(input, size);
                    }
                    catch (IndexOutOfRangeException)
                    {
                        value = -1;
                    }
                    catch (NullReferenceException)
                    {
                        value = -2;
                    }
                    catch (ArrayTypeMismatchException)
                    {
                        value = -3;
                    }
                    hash = Mix(hash, value);
                    hash = Mix(hash, Hash(s_a));
                    hash = Mix(hash, Hash(s_b));
                    hash = Mix(hash, State(size));
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Case(int input, int size)
            {
                var a = s_a;
                var b = s_b;
                switch (input)
                {
                    case 0: return Inclusive(a, size - 2 + size % 3);
                    case 1: return InclusiveToMax(a, size % 3);
                    case 2: return WrappingBound(a, size == 0 ? int.MinValue + 1 : size == 1 ? int.MinValue + 2 : size + size % 2);
                    case 3: return DownToNegative(a, size - 1 + (size % 4 == 3 ? 1 : 0), -(size % 3));
                    case 4: return DownAbove(a, size + (size % 4 == 3 ? 1 : 0), size % 3 - 1);
                    case 5: return CounterAfter(a, size + size % 3 - 1);
                    case 6: return NullBehindATest(a, size % 2 == 0 ? null : b, size, size % 4 is 1 or 2);
                    case 7: return SameArray(a, a, size - 1 + size % 2);
                    case 8: return AfterTheIncrement(a, size - 1 + size % 2);
                    case 9: return StartFromArgument(a, size % 4 - 1, size);
                    case 10: return BoundChangedInTheLoop(a, size);
                    case 11: return ArrayChangedInTheLoop(a, b, size);
                    case 12: return TwoLengths(a, b, size);
                    case 13: return Elements(s_pairs, size + size % 2);
                    case 14: return Covariant(s_objects, size);
                    case 15: return Nest(a, size, size % 3);
                    case 16: return NestInclusive(a, size - 1 + size % 2);
                    case 17: return Jagged(s_rows, size);
                    case 18: return Doubles(s_doubles, size + (size % 4 == 3 ? 1 : 0));
                    case 19: return Bytes(s_bytes, size + 1 - size % 3);
                    case 20: return CounterTwice(a, size);
                    case 21: return Constant16(size);
                    case 22: return LongCounter(a, size + size % 2);
                    case 23: return AllocatingLoop(size, size + size % 2);
                    case 25: return PastTheGuard(a);
                    case 26: return BehindTheGuard(a);
                    case 27: return FromPrevious(a);
                    case 28: return FromNext(a, size - 1 + size % 2);
                    case 29: return Neighbors(a, size - 1 + size % 2);
                    case 30: return TwoBack(a);
                    case 31: return Quads(a, size + size % 3);
                    case 32: return OneAheadInclusive(a, size - 1 + size % 2);
                    case 33: return OneBehindDescending(a, size + size % 2);
                    default: return OffsetBoth(a, size + size % 2);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Inclusive(int[] a, int n)
            {
                var sum = 0;
                for (var i = 0; i <= n; i++)
                {
                    sum += a[i];
                    a[i] = sum;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InclusiveToMax(int[] a, int start)
            {
                var sum = 0;
                for (var i = start; i <= int.MaxValue; i++)
                {
                    sum += a[i];
                    a[i] = i;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WrappingBound(int[] a, int n)
            {
                var sum = 0;
                for (var i = 0; i < n - 3; i++)
                {
                    sum += a[i + 2];
                    a[i + 1] = sum;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DownToNegative(int[] a, int high, int low)
            {
                var sum = 0;
                for (var i = high; i >= low; i--)
                {
                    sum = sum * 3 + a[i];
                    a[i] = sum;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DownAbove(int[] a, int high, int low)
            {
                var sum = 0;
                for (var i = high; i > low; i--)
                {
                    sum += a[i - 1];
                    a[i - 1] ^= i;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CounterAfter(int[] a, int n)
            {
                int i;
                for (i = 0; i < n; i++) a[i] = a[i] + i;
                return i * 1000 + a.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NullBehindATest(int[] a, int[]? maybe, int n, bool read)
            {
                var sum = 0;
                for (var i = 0; i < n; i++)
                {
                    sum += a[i];
                    if (read) sum += maybe![i];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SameArray(int[] a, int[] b, int n)
            {
                for (var i = 0; i < n; i++) a[i] = b[i + 1] * 2 + 1;
                return a.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AfterTheIncrement(int[] a, int n)
            {
                var sum = 0;
                for (var i = 0; i < n;)
                {
                    i++;
                    sum += a[i];
                    a[i - 1] = sum;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StartFromArgument(int[] a, int start, int n)
            {
                for (var i = start; i < n; i++) a[i] += 1;
                return start;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BoundChangedInTheLoop(int[] a, int n)
            {
                for (var i = 0; i < n; i++)
                {
                    a[i] = i;
                    if (i == 1) n += 5;
                }
                return n;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArrayChangedInTheLoop(int[] a, int[] b, int n)
            {
                var sum = 0;
                for (var i = 0; i < n; i++)
                {
                    sum += a[i];
                    if (i == 1) a = b;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoLengths(int[] a, int[] b, int n)
            {
                for (var i = 0; i < n; i++) a[i] = a[i] + b[i];
                return n;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Elements(Pair[] pairs, int n)
            {
                for (var i = 0; i < n; i++)
                {
                    ref var pair = ref pairs[i];
                    pair.X += i;
                    pair.Y += pair.X * 3L;
                }
                return n;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Covariant(object?[] objects, int n)
            {
                for (var i = 0; i < n; i++) objects[i] = i == 2 ? i : "x";
                return n;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nest(int[] a, int n, int start)
            {
                var sum = 0;
                for (var i = 0; i < n; i++)
                {
                    for (var j = start; j < n; j++) sum += a[j] * a[i];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NestInclusive(int[] a, int n)
            {
                var sum = 0;
                for (var i = 0; i < a.Length; i++)
                {
                    for (var j = i; j <= n; j++)
                    {
                        sum += a[j];
                        a[i] += 1;
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Jagged(int[]?[] rows, int n)
            {
                for (var i = 0; i < n; i++)
                {
                    var row = rows[i]!;
                    for (var j = 0; j < row.Length; j++) row[j] += i + j;
                }
                return n;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Doubles(double[] values, int n)
            {
                var sum = 0.0;
                for (var i = 0; i < n; i++)
                {
                    values[i] = values[i] * 0.5 + i;
                    sum += values[i];
                }
                return (int)(sum * 16);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Bytes(byte[] values, int n)
            {
                for (var i = n - 1; i >= 0; i--) values[i] = (byte)(values[i] + i * 37);
                return n;
            }

            // The guard on i + 1 leaves the last trip's read at i + 2 past the end: every array of 2 or more throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastTheGuard(int[] values)
            {
                var result = 0;
                for (var i = 0; i + 1 < values.Length; i++) result += values[i + 2];
                return result;
            }

            // From 1, the read at i - 1 under the guard on i + 1 stays within the array.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BehindTheGuard(int[] values)
            {
                var result = 0;
                for (var i = 1; i + 1 < values.Length; i++) result += values[i - 1];
                return result;
            }

            // Each element from the one before it: an unrolled copy reads i - 1 at every step.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromPrevious(int[] values)
            {
                for (var i = 1; i < values.Length; i++) values[i] = values[i - 1] + 2;
                return values.Length;
            }

            // Each element from the one after it; past the end at every odd size.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromNext(int[] values, int n)
            {
                for (var i = 0; i < n; i++) values[i] = values[i + 1] * 3 - i;
                return n;
            }

            // Both neighbors of each element, folded.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Neighbors(int[] values, int n)
            {
                var sum = 0;
                for (var i = 1; i < n; i++) sum = unchecked(sum * 7 + values[i - 1] * values[i + 1]);
                return sum;
            }

            // Two back, with the counter in the value.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoBack(int[] values)
            {
                for (var i = 2; i < values.Length; i++) values[i] += values[i - 2] - i;
                return values.Length;
            }

            // Four elements a trip under a guard on i + 3, as a UCS-4 decoder reads; past the end at some sizes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Quads(int[] values, int n)
            {
                var sum = 0;
                for (var i = 0; i + 3 < n; i += 4)
                {
                    sum = unchecked(sum * 31 + values[i + 2] * 3 + values[i + 3] * 4 + values[i] + values[i + 1] * 2);
                }
                return sum;
            }

            // A guard on i + 1 with <=.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneAheadInclusive(int[] values, int n)
            {
                for (var i = 0; i + 1 <= n; i++) values[i] += i;
                return n;
            }

            // Counting down under a guard on i - 1, reading behind the counter; past the end at odd sizes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneBehindDescending(int[] values, int n)
            {
                var sum = 0;
                for (var i = n; i - 1 >= 0; i--) sum = unchecked(sum * 7 + values[i - 1]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CounterTwice(int[] a, int n)
            {
                for (var i = 0; i < n; i++)
                {
                    a[i] = i;
                    i++;
                }
                return n;
            }

            // IniArray's shape: a fresh array of a constant length filled by a loop to that length.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Constant16(int rounds)
            {
                var work = new char[16];
                for (var k = 0; k < rounds; k++)
                {
                    for (var j = 0; j < 16; j++) work[j] = (char)('a' + j + k);
                }
                var hash = 0;
                for (var j = 0; j < s_chars.Length; j++) s_chars[j] = work[j];
                foreach (var c in work) hash = hash * 31 + c;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LongCounter(int[] a, long n)
            {
                var sum = 0;
                for (long i = 0; i < n; i++)
                {
                    sum += a[i];
                    a[i] = (int)i;
                }
                return sum;
            }

            // Only a local holds the array, and every iteration allocates: under GC stress each allocation collects, so
            // the versioned loop must keep the array rooted while it reads it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AllocatingLoop(int size, int n)
            {
                var local = Ints(size, 11);
                var sum = 0;
                for (var i = 0; i < n; i++)
                {
                    s_sink = new int[2 + i % 3];
                    sum += local[i] + s_sink.Length;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OffsetBoth(int[] a, int n)
            {
                for (var i = 1; i < n; i++) a[i] = a[i - 1] + a[i + 1];
                return n;
            }

            private static int State(int size)
            {
                var hash = size;
                foreach (var pair in s_pairs) hash = Mix(Mix(hash, pair.X), (int)(pair.Y ^ (pair.Y >> 32)));
                foreach (var value in s_doubles)
                {
                    var bits = BitConverter.DoubleToInt64Bits(value);
                    hash = Mix(hash, (int)(bits ^ (bits >> 32)));
                }
                foreach (var value in s_bytes) hash = Mix(hash, value);
                foreach (var value in s_chars) hash = Mix(hash, value);
                foreach (var row in s_rows) hash = Mix(hash, row is null ? -7 : Hash(row));
                foreach (var item in s_objects) hash = Mix(hash, item switch { string text => text.Length + 1, int number => number + 100, _ => 0 });
                return hash;
            }

            private static int[] Ints(int size, int seed)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * seed * 7919 - 1000;
                return data;
            }

            private static int[]?[] Rows(int size)
            {
                var rows = new int[]?[size];
                for (var index = 0; index < size; index++) rows[index] = size % 5 == 4 && index == 2 ? null : Ints(index % 3 + 1, index);
                return rows;
            }

            private static int Hash(int[] values)
            {
                var hash = values.Length;
                foreach (var value in values) hash = Mix(hash, value);
                return hash;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    public static TheoryData<FinalWasmOptimization> Levels() =>
        [FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    [Theory]
    [MemberData(nameof(Levels))]
    public void VersionedElementLoopsMatchDesktop(FinalWasmOptimization level) =>
        runner.Run(new(
            $"ElementAccessVersioningCorpus{level}",
            "NetWasm.Correctness.ElementAccessVersioning",
            Source,
            [.. Enumerable.Range(0, 34)])
        {
            Optimization = level,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}

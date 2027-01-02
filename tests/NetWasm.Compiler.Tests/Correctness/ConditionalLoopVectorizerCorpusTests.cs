// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over numbers with a condition or an early exit, against desktop. A search returns the first match's index, value
// or counter wherever the match is: at every position of every length up to 21, which puts it in each lane of each vector
// and in the elements left over, with a second match after it, and nowhere. Every element type runs, unsigned ones above
// the signed range, and every comparison, floating ones with NaN on either side, where a comparison and the negation the
// compiler branches on differ. Counts and conditional sums run at the same lengths; a checked sum overflows at each
// position in turn, upward and downward, and only on the way to a total that fits, which a catch observes through the
// value the loop left. Loops the vector form must not change: a condition that divides by an element, a null array, an end
// past the array, a counter that starts below it, a body that writes what it reads, and a list changed while it is read.
// Last, loops inside a loop, whose addresses one test ahead of both may cover.
public sealed class ConditionalLoopVectorizerCorpusTests(CorrectnessTestRunner runner)
{
    // As the SDK sets it; without it a query does not become a loop.
    private static readonly ImmutableDictionary<string, bool> s_switches =
        ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false);

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.ConditionalLoops;

        public static class EntryPoint
        {
            private const int Longest = 21;

            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= Longest; size++)
                {
                    // At -1 nothing matches.
                    for (var at = -1; at < size; at++)
                    {
                        hash = Mix(hash, input switch
                        {
                            0 => Ints(size, at),
                            1 => UInts(size, at),
                            2 => Longs(size, at),
                            3 => ULongs(size, at),
                            4 => Floats(size, at),
                            5 => Doubles(size, at),
                            6 => Comparisons(Mixed(size, at)),
                            7 => FloatComparisons(Mixed(size, at)),
                            8 => Lists(size, at),
                            9 => Spans(size, at),
                            10 => Counters(Mixed(size, at)),
                            11 => Counts(Mixed(size, at)),
                            12 => Sums(Mixed(size, at)),
                            13 => Overflows(size, at, int.MaxValue, 1),
                            14 => Overflows(size, at, int.MinValue, -1),
                            15 => PassesThrough(size, at),
                            16 => Divides(Mixed(size, at)),
                            17 => PastTheEnd(Mixed(size, at)),
                            18 => BeforeTheStart(Mixed(size, at)),
                            19 => Null(size),
                            20 => WritesWhatItReads(Mixed(size, at)),
                            21 => ChangedList(size, at),
                            22 => Wrapped(Mixed(size, at)),
                            23 => Labels(size, at),
                            24 => Assigned(size, at),
                            25 => Amounts(size, at),
                            26 => Unchecked(Mixed(size, at)),
                            27 => OutsideTheSpan(Mixed(size, at)),
                            28 => Mix(Products(size, at, 1), Products(size, at, -1)),
                            29 => RunningSums(size, at),
                            30 => FixedCounts(Mixed(size, at)),
                            31 => Nests(size, at),
                            32 => StepsFirst(size, at),
                            33 => StepsFirstPastTheEnd(Mixed(size, at)),
                            34 => ListQueries(size, at),
                            35 => ListQueriesThatThrow(size, at),
                            36 => StepsOnAMatch(Matches(size, at)),
                            37 => size == Longest && at < 1 ? PastWhatThereIs(Matches(size, at)) : 0,
                            _ => 0,
                        });
                    }
                }
                return hash;
            }

            // Elements below 100, with a match at `at` and, two further on, another.
            private static int[] Matches(int size, int at)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * 7 % 100;
                if (at >= 0) data[at] = 1000 + at;
                if (at >= 0 && at + 2 < size) data[at + 2] = 5000;
                return data;
            }

            // Small values of both signs, with an extreme one at `at`.
            private static int[] Mixed(int size, int at)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * 37 % 11 - 5;
                if (at >= 0) data[at] = (at & 1) == 0 ? int.MinValue : int.MaxValue;
                return data;
            }

            private static int Ints(int size, int at)
            {
                var data = Matches(size, at);
                return Mix(Mix(IndexOver(data, 500), ValueOver(data, 500)), AnyOver(data, 500) ? 1 : 0);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOver(int[] values, int limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return i;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ValueOver(int[] values, int limit)
            {
                foreach (var value in values) if (value > limit) return value;
                return 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AnyOver(int[] values, int limit)
            {
                foreach (var value in values) if (value > limit) return true;
                return false;
            }

            // Matches above int.MaxValue, which a signed comparison takes for negative.
            private static int UInts(int size, int at)
            {
                var source = Matches(size, at);
                var data = new uint[size];
                for (var index = 0; index < size; index++) data[index] = source[index] > 500 ? 0xF0000000u + (uint)index : (uint)source[index];
                return Mix(IndexOverUnsigned(data, 0x80000000u), CountOverUnsigned(data, 50u));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOverUnsigned(uint[] values, uint limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return i;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountOverUnsigned(uint[] values, uint limit)
            {
                var count = 0;
                foreach (var value in values) if (value > limit) count++;
                return count;
            }

            private static int Longs(int size, int at)
            {
                var source = Matches(size, at);
                var data = new long[size];
                for (var index = 0; index < size; index++) data[index] = source[index] * 0x100000001L;
                return Mix(IndexOverLong(data, 500L << 32), CountOverLong(data, 50L << 32));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOverLong(long[] values, long limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return i;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountOverLong(long[] values, long limit)
            {
                var count = 0;
                foreach (var value in values) if (value > limit) count++;
                return count;
            }

            private static int ULongs(int size, int at)
            {
                var source = Matches(size, at);
                var data = new ulong[size];
                for (var index = 0; index < size; index++) data[index] = source[index] > 500 ? 0xF000000000000000ul + (ulong)index : (ulong)source[index];
                return IndexOverULong(data, 0x8000000000000000ul);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOverULong(ulong[] values, ulong limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return i;
                return -1;
            }

            private static int Floats(int size, int at)
            {
                var source = Matches(size, at);
                var data = new float[size];
                for (var index = 0; index < size; index++) data[index] = index % 5 == 3 ? float.NaN : source[index] + 0.5f;
                if (at >= 0) data[at] = 1000.5f;
                return Mix(IndexOverFloat(data, 500f), IndexOverFloat(data, float.NaN));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOverFloat(float[] values, float limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return i;
                return -1;
            }

            private static int Doubles(int size, int at)
            {
                var source = Matches(size, at);
                var data = new double[size];
                for (var index = 0; index < size; index++) data[index] = index % 5 == 3 ? double.NaN : source[index] + 0.25;
                if (at >= 0) data[at] = 1000.25;
                return Mix(IndexOverDouble(data, 500), IndexOverDouble(data, double.NaN));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOverDouble(double[] values, double limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return i;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Comparisons(int[] values)
            {
                int equal = -1, different = -1, less = -1, atMost = -1, atLeast = -1, masked = -1;
                for (var i = 0; i < values.Length; i++) if (values[i] == int.MaxValue) { equal = i; break; }
                for (var i = 0; i < values.Length; i++) if (values[i] != -5) { different = i; break; }
                for (var i = 0; i < values.Length; i++) if (values[i] < -100) { less = i; break; }
                for (var i = 0; i < values.Length; i++) if (values[i] <= int.MinValue) { atMost = i; break; }
                for (var i = 0; i < values.Length; i++) if (values[i] >= 6) { atLeast = i; break; }
                for (var i = 0; i < values.Length; i++) if ((values[i] * 3 & 7) == 4) { masked = i; break; }
                return Mix(Mix(Mix(Mix(Mix(equal, different), less), atMost), atLeast), masked);
            }

            // Each comparison and its negation, over NaN, infinities and both zeros.
            private static int FloatComparisons(int[] source)
            {
                var data = new float[source.Length];
                for (var i = 0; i < data.Length; i++)
                {
                    data[i] = source[i] switch { int.MinValue => float.NaN, int.MaxValue => float.PositiveInfinity, 0 => -0f, var value => value };
                }
                var hash = 17;
                foreach (var limit in (float[])[0f, 4f, float.NaN, float.NegativeInfinity])
                {
                    hash = Mix(Mix(Mix(hash, Less(data, limit)), NotLess(data, limit)), Mix(AtLeast(data, limit), NotAtLeast(data, limit)));
                    hash = Mix(Mix(hash, Same(data, limit)), Different(data, limit));
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Less(float[] values, float limit) { for (var i = 0; i < values.Length; i++) if (values[i] < limit) return i; return -1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NotLess(float[] values, float limit) { for (var i = 0; i < values.Length; i++) if (!(values[i] < limit)) return i; return -1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AtLeast(float[] values, float limit) { for (var i = 0; i < values.Length; i++) if (values[i] >= limit) return i; return -1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NotAtLeast(float[] values, float limit) { for (var i = 0; i < values.Length; i++) if (!(values[i] >= limit)) return i; return -1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Same(float[] values, float limit) { for (var i = 0; i < values.Length; i++) if (values[i] == limit) return i; return -1; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Different(float[] values, float limit) { for (var i = 0; i < values.Length; i++) if (values[i] != limit) return i; return -1; }

            private static int Lists(int size, int at)
            {
                var list = new List<int>(Matches(size, at));
                return Mix(AnyInList(list, 500) ? 1 : 0, FirstInList(list, 500));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AnyInList(List<int> values, int limit)
            {
                foreach (var value in values) if (value > limit) return true;
                return false;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FirstInList(List<int> values, int limit)
            {
                foreach (var value in values) if (value > limit) return value;
                return 0;
            }

            private static int Spans(int size, int at)
            {
                var data = Matches(size + 2, at);
                return Mix(Mix(AnyInSpan(data.AsSpan(0, size), 500) ? 1 : 0, IndexInSpan(data.AsSpan(1, size), 500)),
                    Mix(Mix(SumInSpan(data.AsSpan(0, size), 50), SumPastSpan(data.AsSpan(0, size), 50)), Mix(SumBehindInSpan(data.AsSpan(0, size), 50), SumOverSpan(data.AsSpan(0, size), 50))));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AnyInSpan(ReadOnlySpan<int> values, int limit)
            {
                foreach (var value in values) if (value > limit) return true;
                return false;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexInSpan(ReadOnlySpan<int> values, int limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return i;
                return -1;
            }

            // The element is read, and its index checked, again for each match.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumInSpan(ReadOnlySpan<int> values, int limit)
            {
                var sum = 0;
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) sum += values[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOverSpan(ReadOnlySpan<int> values, int limit)
            {
                var sum = 0;
                foreach (var value in values) if (value > limit) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumBehindInSpan(ReadOnlySpan<int> values, int limit)
            {
                var sum = 0;
                for (var i = 1; i < values.Length; i++) if (values[i - 1] > limit) sum += values[i];
                return sum;
            }

            // Only a match reads the next element, which the last one does not have.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumPastSpan(ReadOnlySpan<int> values, int limit)
            {
                int i = 0, sum = 0;
                try
                {
                    for (; i < values.Length; i++) if (values[i] > limit) sum += values[i + 1];
                    return sum;
                }
                catch (IndexOutOfRangeException) { return Mix(i, sum); }
            }

            // The counter and the element copy read after the loop, whichever way it ended.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counters(int[] values)
            {
                int i, last = 77;
                for (i = 0; i < values.Length; i++)
                {
                    last = values[i];
                    if (last > 100) break;
                }
                return Mix(i, last);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counts(int[] values)
            {
                int positive = 0, small = 3, even = 0;
                foreach (var value in values) if (value > 0) positive++;
                foreach (var value in values) if (value < -100) small++;
                foreach (var value in values) if ((value & 1) == 0) even += 2;
                return Mix(Mix(positive, small), even);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sums(int[] values)
            {
                var wrapping = 5;
                var wide = 7L;
                foreach (var value in values) if (value > 0) wrapping = unchecked(wrapping + value * 3);
                foreach (var value in values) if ((value & 1) != 0) wide += value;
                return Mix(wrapping, (int)(wide ^ (wide >> 32)));
            }

            // The sum starts one step from the limit, so the element at `at` passes it; at -1 none does.
            private static int Overflows(int size, int at, int start, int step)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = 2 * index + 1;
                if (at >= 0) data[at] = 2 * step;
                return CheckedSum(data, start);
            }

            // The sum passes the limit at `at` and the next element would bring it back, so only the prefix overflows.
            private static int PassesThrough(int size, int at)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = 2 * index + 1;
                if (at >= 0) data[at] = 100;
                if (at >= 0 && at + 1 < size) data[at + 1] = -1000;
                return CheckedSum(data, int.MaxValue - 50);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CheckedSum(int[] values, int sum)
            {
                try
                {
                    foreach (var value in values) if ((value & 1) == 0) sum = checked(sum + value);
                    return sum;
                }
                catch (OverflowException) { return Mix(sum, 1); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Divides(int[] values)
            {
                var i = 0;
                try
                {
                    for (; i < values.Length; i++) if (100 / values[i] == 50) return i;
                    return -1;
                }
                catch (DivideByZeroException) { return Mix(i, 2); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastTheEnd(int[] values)
            {
                int i = 0, count = 0;
                try
                {
                    for (; i < values.Length + 3; i++) if (values[i] > 0) count++;
                    return count;
                }
                catch (IndexOutOfRangeException) { return Mix(i, count); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeTheStart(int[] values)
            {
                int i = -2, count = 0;
                try
                {
                    for (; i < values.Length; i++) if (values[i] > 0) count++;
                    return count;
                }
                catch (IndexOutOfRangeException) { return Mix(i, count); }
            }

            // Offsets that wrap: from int.MinValue, the first and the last index are in bounds and most between are not; from
            // int.MaxValue to below it, both are in bounds and the loop runs no iteration.
            private static int Wrapped(int[] values)
            {
                // 0, which the compiler does not see: constant ends would decide the loops.
                var zero = values.Length >> 8;
                return Mix(Mix(UpWrapped(values, int.MinValue + zero, int.MaxValue - zero), UpWrappedInSpan(values, int.MinValue + zero, int.MaxValue - zero)),
                    Mix(DownWrapped(values, int.MaxValue - zero, int.MinValue + 10 + zero), DownWrappedInSpan(values, int.MaxValue - zero, int.MinValue + 10 + zero)));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UpWrapped(int[] values, int start, int end)
            {
                int i = start, count = 0;
                try
                {
                    for (; i < end; i++) if (values[i - 2147483646] > 0) count++;
                    return Mix(i, count);
                }
                catch (IndexOutOfRangeException) { return Mix(i, count + 100); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UpWrappedInSpan(ReadOnlySpan<int> values, int start, int end)
            {
                int i = start, count = 0;
                try
                {
                    for (; i < end; i++) if (values[i - 2147483646] > 0) count++;
                    return Mix(i, count);
                }
                catch (IndexOutOfRangeException) { return Mix(i, count + 100); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DownWrapped(int[] values, int start, int end)
            {
                int i = start, count = 0;
                try
                {
                    for (; i < end; i++) if (values[i - 2147483640] > 0) count++;
                    return Mix(i, count);
                }
                catch (IndexOutOfRangeException) { return Mix(i, count + 100); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DownWrappedInSpan(ReadOnlySpan<int> values, int start, int end)
            {
                int i = start, count = 0;
                try
                {
                    for (; i < end; i++) if (values[i - 2147483640] > 0) count++;
                    return Mix(i, count);
                }
                catch (IndexOutOfRangeException) { return Mix(i, count + 100); }
            }

            private static int Null(int size)
            {
                try { return IndexWithin(null!, size, 3); }
                catch (NullReferenceException) { return 5; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexWithin(int[] values, int length, int limit)
            {
                for (var i = 0; i < length; i++) if (values[i] > limit) return i;
                return -1;
            }

            // Each match changes the element the next iteration reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WritesWhatItReads(int[] values)
            {
                var count = 0;
                for (var i = 0; i + 1 < values.Length; i++)
                {
                    if (values[i] > 2) { count++; values[i + 1] = values[i] - 1; }
                }
                return Mix(count, values.Length == 0 ? 0 : values[^1]);
            }

            // The match reads another array, or span, that ends before the matches do or is null.
            private static int Labels(int size, int at)
            {
                var data = Matches(size, at);
                var labels = new int[size / 2];
                for (var index = 0; index < labels.Length; index++) labels[index] = 3 * index + 1;
                var hash = 0;
                try { hash = LabelOver(data, labels, 500); }
                catch (IndexOutOfRangeException) { hash = -2; }
                try { hash = Mix(hash, LabelOver(data, null!, 500)); }
                catch (NullReferenceException) { hash = Mix(hash, -3); }
                try { return Mix(hash, LabelInSpan(data, labels, 500)); }
                catch (IndexOutOfRangeException) { return Mix(hash, -4); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LabelOver(int[] values, int[] labels, int limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return labels[i];
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LabelInSpan(ReadOnlySpan<int> values, ReadOnlySpan<int> labels, int limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) return labels[i];
                return -1;
            }

            // Only a match reads the amounts, which may be null or too few.
            private static int Amounts(int size, int at)
            {
                var data = Matches(size, at);
                var hash = AmountOver(data, Matches(size, -1), 500);
                try { hash = Mix(hash, AmountOver(data, null!, 500)); }
                catch (NullReferenceException) { hash = Mix(hash, -3); }
                try { return Mix(hash, AmountOver(data, new int[size / 2], 500)); }
                catch (IndexOutOfRangeException) { return Mix(hash, -4); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AmountOver(int[] values, int[] amounts, int limit)
            {
                var sum = 7;
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) sum += amounts[i];
                return sum;
            }

            // Each iteration reads the sum the ones before it made, which no vector of iterations has.
            private static int RunningSums(int size, int at)
            {
                var (matches, mixed) = (Matches(size, at), Mixed(size, at));
                var hash = Mix(Mix(OverSum(matches), OverSum(mixed)), Mix(SumOfSums(matches, 20), SumOfSums(mixed, 0)));
                hash = Mix(hash, CheckedOverSum(new List<int>(matches)));
                try { return Mix(hash, CheckedOverSum(new List<int>(mixed))); }
                catch (OverflowException) { return Mix(hash, -5); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OverSum(int[] values)
            {
                var sum = 0;
                for (var i = 0; i < values.Length; i++) if (values[i] > sum) sum += values[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfSums(int[] values, int limit)
            {
                int a = 0, b = 0;
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) { a += values[i]; b += a; }
                return Mix(a, b);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CheckedOverSum(List<int> values)
            {
                var sum = 1;
                foreach (var value in values) if (value > sum) sum = checked(sum + value);
                return sum;
            }

            // Three times one element is past an int, though its sum with the start is not.
            private static int Products(int size, int at, int sign)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = sign * (index % 3);
                if (at >= 0) data[at] = sign * 800_000_000;
                try { return TripledFrom(data, -sign * 1_000_000_000); }
                catch (OverflowException) { return -5; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TripledFrom(int[] values, int start)
            {
                var sum = start;
                for (var i = 0; i < values.Length; i++) if (values[i] != 1) sum = checked(sum + values[i] * 3);
                return sum;
            }

            // The first index is below the span, or the last one past it, and every other is in it.
            private static int OutsideTheSpan(int[] values)
            {
                var hash = CountBetween(values, 0, values.Length, -3);
                try { hash = Mix(hash, CountBetween(values, -1, values.Length, -3)); }
                catch (IndexOutOfRangeException) { hash = Mix(hash, -2); }
                try { return Mix(hash, CountBetween(values, 0, values.Length + 1, -3)); }
                catch (IndexOutOfRangeException) { return Mix(hash, -4); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountBetween(ReadOnlySpan<int> values, int start, int end, int limit)
            {
                var count = 0;
                for (var i = start; i < end; i++) if (values[i] > limit) count++;
                return count;
            }

            // No index check: from int.MaxValue to below it runs no iteration, though end - start wraps to 11.
            private static int Unchecked(int[] values)
            {
                if (values.Length < 2) return 0;
                var zero = values.Length >> 8;
                ref var second = ref values[1];
                return Mix(CountFrom(ref second, -1, values.Length - 1, -3), CountFrom(ref second, int.MaxValue - zero, int.MinValue + 10 + zero, -100));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountFrom(ref int first, int start, int end, int limit)
            {
                var count = 0;
                for (var i = start; i < end; i++) if (Unsafe.Add(ref first, i) > limit) count++;
                return count;
            }

            private static int Assigned(int size, int at)
            {
                var data = Matches(size, at);
                var hash = AssignedInCondition(data, 50);
                Cleared(data, 50);
                foreach (var value in data) hash = Mix(hash, value);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AssignedInCondition(int[] values, int limit)
            {
                int last = -1, count = 0;
                for (var i = 0; i < values.Length; i++) if ((last = values[i]) > limit) count++;
                return Mix(count, last);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Cleared(Span<int> values, int limit)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > limit) values[i] = -limit;
            }

            // The list changes at the match, and reading goes on: the enumerator throws at the next element.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ChangedList(int size, int at)
            {
                var list = new List<int>(Matches(size, at));
                var count = 0;
                try
                {
                    foreach (var value in list) if (value > 500) { count++; list.Add(1); }
                    return count;
                }
                catch (InvalidOperationException) { return Mix(count, list.Count); }
            }

            private static int FixedCounts(int[] values)
            {
                var hash = 0;
                try
                {
                    hash = FirstThree(values, 50);
                    hash = Mix(hash, FirstEight(values, 50));
                    hash = Mix(hash, FirstNine(values, 50));
                    return Mix(hash, FromTwoToTen(values, 50));
                }
                catch (IndexOutOfRangeException) { return Mix(hash, -1); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FirstThree(int[] values, int limit)
            {
                var count = 0;
                for (var i = 0; i < 3; i++) if (values[i] > limit) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FirstEight(int[] values, int limit)
            {
                var count = 0;
                for (var i = 0; i < 8; i++) if (values[i] > limit) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FirstNine(int[] values, int limit)
            {
                var count = 0;
                for (var i = 0; i < 9; i++) if (values[i] > limit) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromTwoToTen(int[] values, int limit)
            {
                var count = 0;
                for (var i = 2; i <= 10; i++) if (values[i] > limit) count++;
                return count;
            }

            // Each of a few values looked for among the elements, and multiplied by them; an address of null is read only where
            // there is an element.
            private static int Nests(int size, int at)
            {
                var data = Matches(size, at);
                Array.Resize(ref data, size + 1);
                int[] wanted = [-1, 2000, 5000, 14, 1000 + at, 0];
                var hash = Mix(NestedIndex(ref wanted[0], wanted.Length, ref data[0], size), NestedTotal(ref wanted[0], wanted.Length, ref data[0], size));
                hash = Mix(hash, NestedIndex(ref wanted[1], 4, ref wanted[2], 3));
                try { hash = Mix(hash, NestedIndex(ref wanted[0], wanted.Length, ref Unsafe.NullRef<int>(), size)); }
                catch (NullReferenceException) { hash = Mix(hash, -7); }
                try { hash = Mix(hash, NestedTotal(ref Unsafe.NullRef<int>(), at + 1, ref data[0], size)); }
                catch (NullReferenceException) { hash = Mix(hash, -8); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NestedIndex(ref int first, int count, ref int values, int valueCount)
            {
                for (var i = 0; i < count; i++)
                {
                    var wanted = Unsafe.Add(ref first, i);
                    for (var j = 0; j < valueCount; j++) if (Unsafe.Add(ref values, j) == wanted) return i * 100 + j;
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NestedTotal(ref int first, int count, ref int values, int valueCount)
            {
                var total = 0;
                for (var i = 0; i < count; i++)
                {
                    var factor = Unsafe.Add(ref first, i);
                    for (var j = 0; j < valueCount; j++) total += Unsafe.Add(ref values, j) * factor;
                }
                return total;
            }

            // The index steps before the condition, and the loop goes back where its test holds.
            private static int StepsFirst(int size, int at)
            {
                var data = Matches(size, at);
                var hash = Mix(SumSteppingFirst(data, 500), IndexSteppingFirst(data, 500, size));
                hash = Mix(hash, SumSteppingFirst(Mixed(size, at), -2));
                hash = Mix(Mix(hash, CountSteppingFirst(data, 50, 0)), CountSteppingFirst(data, 50, 3));
                return Mix(hash, SumSteppingInTheIndex(data, 500));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumSteppingFirst(int[] values, int limit)
            {
                int i = 0, sum = 0;
                while (i < values.Length)
                {
                    var value = values[i];
                    i++;
                    if (value > limit) sum = unchecked(sum + value);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexSteppingFirst(int[] values, int limit, int end)
            {
                var i = 0;
                while (i < end)
                {
                    var value = values[i];
                    i++;
                    if (value > limit) return i;
                }
                return -i;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountSteppingFirst(ReadOnlySpan<int> values, int limit, int start)
            {
                int i = start, count = 0;
                while (i < values.Length)
                {
                    var value = values[i];
                    i++;
                    if (value > limit) count++;
                }
                return Mix(count, i);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumSteppingInTheIndex(int[] values, int limit)
            {
                int i = 0, sum = 0;
                while (i < values.Length)
                {
                    var value = values[i++];
                    if (value > limit) sum = unchecked(sum + value);
                }
                return sum;
            }

            // The counter would go far past the elements, and past the memory: only a condition, or leaving early, keeps the loops from
            // reading there.
            private static int PastWhatThereIs(int[] values)
            {
                const int Far = 40_000_000;
                ref var first = ref MemoryMarshal.GetArrayDataReference(values);
                var hash = Mix(SumBehind(ref first, values.Length, Far), SumWithinSpan(values, Far));
                int[] few = [int.MaxValue - 3, 1, 2, 5, 0, 7, 7, 7];
                ref var start = ref MemoryMarshal.GetArrayDataReference(few);
                try { hash = Mix(hash, CheckedBehind(ref start, Far)); }
                catch (OverflowException) { hash = Mix(hash, 101); }
                try { hash = Mix(hash, CheckedMatchesBehind(ref start, 0, Far)); }
                catch (OverflowException) { hash = Mix(hash, 107); }
                try { hash = Mix(hash, QuotientsBehind(ref start, Far)); }
                catch (DivideByZeroException) { hash = Mix(hash, 102); }
                try { hash = Mix(hash, RemaindersBehind(ref start, Far)); }
                catch (DivideByZeroException) { hash = Mix(hash, 103); }
                try { ThrowAt(ref start, Far, 5); }
                catch (InvalidOperationException) { hash = Mix(hash, 104); }
                hash = Mix(hash, Mix(FindInt(ref start, Far, 7), FindInt(ref start, few.Length, 8)));
                long[] longs = [1L << 40, 2, 3, 4, 5];
                double[] doubles = [0.5, double.NaN, 2.5, 4.5, 5.5];
                hash = Mix(hash, Mix(FindLong(ref longs[0], Far, 5), FindDouble(ref doubles[0], Far, 5.5)));
                hash = Mix(hash, Mix(SumFlagged(few, values), CheckedInSpan(values.AsSpan(1))));
                try { hash = Mix(hash, SumFlagged(values, few.AsSpan(0, 3))); }
                catch (IndexOutOfRangeException) { hash = Mix(hash, 105); }
                try { hash = Mix(hash, CheckedInSpan(few)); }
                catch (OverflowException) { hash = Mix(hash, 106); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CheckedBehind(ref int first, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) sum = checked(sum + Unsafe.Add(ref first, i));
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CheckedMatchesBehind(ref int first, int limit, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) if (Unsafe.Add(ref first, i) > limit) sum = checked(sum + Unsafe.Add(ref first, i));
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int QuotientsBehind(ref int first, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) sum += 1000 / Unsafe.Add(ref first, i);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RemaindersBehind(ref int first, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) sum += 1000 % Unsafe.Add(ref first, i);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ThrowAt(ref int first, int end, int value)
            {
                for (var i = 0; i < end; i++) if (Unsafe.Add(ref first, i) == value) throw new InvalidOperationException();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FindInt(ref int first, int end, int value)
            {
                for (var i = 0; i < end; i++) if (Unsafe.Add(ref first, i) == value) return i;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FindLong(ref long first, int end, long value)
            {
                for (var i = 0; i < end; i++) if (Unsafe.Add(ref first, i) == value) return i;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FindDouble(ref double first, int end, double value)
            {
                for (var i = 0; i < end; i++) if (Unsafe.Add(ref first, i) == value) return i;
                return -1;
            }

            // The lengths of these spans are known, so both may run in vectors: the first where the flags are at least as many.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumFlagged(ReadOnlySpan<int> flags, ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var i = 0; i < flags.Length; i++) if (flags[i] > 1) sum += values[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CheckedInSpan(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var i = 0; i < values.Length; i++) sum = checked(sum + values[i]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumBehind(ref int first, int length, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) if (i < length) sum += Unsafe.Add(ref first, i);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumWithinSpan(ReadOnlySpan<int> values, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) if ((uint)i < (uint)values.Length) sum += values[i];
                return sum;
            }

            // An element that does not match is read again for good, so a vector loop, which ends, is none of these. Here all match.
            private static int StepsOnAMatch(int[] values) => Mix(Mix(SumPastSkippedStepsToItsLength(values, int.MinValue), Mix(Mix(
                SumPastSkippedSteps(values, int.MinValue, values.Length), SumWithStepsOnOneSide(values, int.MinValue, values.Length)),
                CountPastSkippedSteps(values, int.MinValue, values.Length))),
                SumPastSkippedStepsByReference(ref MemoryMarshal.GetArrayDataReference(values), int.MinValue, values.Length));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumPastSkippedSteps(int[] values, int limit, int end)
            {
                int i = 0, sum = 0;
                while (i < end)
                {
                    var value = values[i];
                    if (value <= limit) continue;
                    i++;
                    sum = unchecked(sum + value);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumPastSkippedStepsToItsLength(int[] values, int limit)
            {
                int i = 0, sum = 0;
                while (i < values.Length)
                {
                    var value = values[i];
                    if (value <= limit) continue;
                    i++;
                    sum = unchecked(sum + value);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumWithStepsOnOneSide(int[] values, int limit, int end)
            {
                int i = 0, sum = 0;
                while (i < end)
                {
                    var value = values[i];
                    if (value > limit)
                    {
                        sum = unchecked(sum + value);
                        i++;
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountPastSkippedSteps(int[] values, int limit, int end)
            {
                var count = 0;
                for (var i = 0; i < end;)
                {
                    if (values[i] <= limit) continue;
                    i++;
                    count++;
                }
                return count;
            }

            // Nothing checks this one's index: a vector loop would read what lies behind an element the loop never gets past.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumPastSkippedStepsByReference(ref int values, int limit, int end)
            {
                int i = 0, sum = 0;
                while (i < end)
                {
                    var value = Unsafe.Add(ref values, i);
                    if (value <= limit) continue;
                    i++;
                    sum = unchecked(sum + value);
                }
                return sum;
            }

            // Ends past the array's, and an index before its first: what ran until then stays.
            private static int StepsFirstPastTheEnd(int[] values)
            {
                var hash = 17;
                foreach (var start in (int[])[-1, 0, 2])
                {
                    foreach (var extra in (int[])[-1, 0, 1, 9])
                    {
                        var sum = 0;
                        try { SumToSteppingFirst(values, 0, start, values.Length + extra, ref sum); }
                        catch (IndexOutOfRangeException) { hash = Mix(hash, 3); }
                        hash = Mix(hash, sum);
                    }
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SumToSteppingFirst(int[] values, int limit, int i, int end, ref int result)
            {
                var sum = 0;
                try
                {
                    while (i < end)
                    {
                        var value = values[i];
                        i++;
                        if (value > limit) sum = unchecked(sum + value);
                    }
                }
                finally
                {
                    result = Mix(sum, i);
                }
            }

            private static int ListQueries(int size, int at)
            {
                var list = new List<int>(size + 5);
                list.AddRange(Matches(size, at));
                var hash = Mix(SumOfMatches(list, 500), SumOfSelected(list));
                hash = Mix(hash, CountOfMatches(list, 50));
                foreach (var value in list) hash = Mix(hash, value);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfMatches(List<int> values, int limit) => values.Where(value => value > limit).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfSelected(List<int> values) => values.Select(value => value * 3).Select(value => value + 1).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountOfMatches(List<int> values, int limit) => values.Where(value => value > limit).Count();

            // No list, a sum past the largest number, and a list that changes while it is read.
            private static int ListQueriesThatThrow(int size, int at)
            {
                var hash = 17;
                try { hash = Mix(hash, SumOfSelected(null!)); }
                catch (ArgumentNullException) { hash = Mix(hash, 1); }
                var list = new List<int>(Matches(size, -1));
                if (at >= 0) list[at] = int.MaxValue;
                if (at >= 0 && at + 2 < size) list[at + 2] = 1000;
                try { hash = Mix(hash, SumOfMatches(list, 500)); }
                catch (OverflowException) { hash = Mix(hash, 2); }
                try { hash = Mix(hash, SumWhileItChanges(list, 500)); }
                catch (InvalidOperationException) { hash = Mix(hash, 3); }
                catch (OverflowException) { hash = Mix(hash, 4); }
                return Mix(hash, list.Count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumWhileItChanges(List<int> values, int limit) => values.Where(value =>
            {
                if (value <= limit) return false;
                if (values.Count < 40) values.Add(0);
                return true;
            }).Sum();

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    // O0 keeps the loops, which the vector form must agree with.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ConditionalLoopsMatchDesktopAcrossCompilerProfilesAndTargets(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ConditionalLoopVectorizerCorpus" + optimization,
            "NetWasm.Correctness.ConditionalLoops",
            Source,
            [.. Enumerable.Range(0, 38)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            FeatureSwitches = s_switches,
        });

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void EveryConditionalLoopRunsAsVectors(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ConditionalLoops" + target + optimization, Source);

        // Not the four Wrapped loops, whose offsets are past the ones a vector loop takes, nor IndexWithin, which only reads null,
        // nor SumPastSpan, whose index check only a match makes, nor Cleared, which stores,
        // nor OverSum, SumOfSums and CheckedOverSum, which read a sum they make, nor FirstThree and FirstEight, whose few
        // iterations run without a loop, nor SumSteppingInTheIndex, which steps between reading the index and the element, nor
        // CountSteppingFirst, which steps before the condition and ends at a span's own length, nor CountOfMatches, whose loop is
        // LINQ's own over the list's span, nor the five that step only on a match and so may never end, nor those that read through
        // a reference of unknown length behind a condition or in a loop that may end early: NestedIndex, SumBehind,
        // CheckedMatchesBehind, ThrowAt and the three Finds. SumWithinSpan is one: its span's length is known, so the entry leaves
        // an end past it to the loop as it was.
        string[] loops =
        [
            "AmountOver", "AnyInList", "AnyInSpan", "AnyOver", "AssignedInCondition", "AtLeast", "BeforeTheStart", "CheckedSum", "Comparisons", "CountBetween",
            "CountFrom", "CountOverUnsigned", "Counters", "Counts", "Different", "FirstInList", "FirstNine", "FromTwoToTen", "IndexInSpan", "IndexOver",
            "IndexOverDouble", "IndexOverFloat", "IndexOverLong", "IndexOverULong", "IndexOverUnsigned", "IndexSteppingFirst", "LabelInSpan", "LabelOver", "Less", "NotAtLeast", "NotLess",
            "PastTheEnd", "Same", "SumBehindInSpan", "SumFlagged", "SumInSpan", "SumOfMatches", "SumOverSpan", "SumSteppingFirst", "SumToSteppingFirst", "SumWithinSpan", "Sums", "TripledFrom", "ValueOver",
        ];
        var compiled = Compile(assets, assembly, target, optimization, null);
        var missing = loops.Concat(["SumOfSelected", "SumPastSkippedSteps", "SumPastSkippedStepsToItsLength", "SumWithStepsOnOneSide", "CountPastSkippedSteps", "SumPastSkippedStepsByReference",
            "NestedIndex", "SumBehind", "CheckedBehind", "CheckedMatchesBehind", "QuotientsBehind", "RemaindersBehind", "CheckedInSpan", "ThrowAt", "FindInt", "FindLong", "FindDouble"]).Except(Bodies(compiled).Select(static body => body.Method.Definition.Name));
        Assert.True(!missing.Any(), "not in the program: " + string.Join(", ", missing));
        var actual = string.Join(", ", Vectorized(compiled));
        Assert.True(string.Join(", ", loops) == actual, "vectorized: " + actual);
        // The list's own loop compares its version once, and the sum has no condition.
        var computing = Computing(compiled);
        Assert.Contains("SumOfSelected", computing);
        // A checked sum without a condition compares nothing, so the list above has neither the one whose span's length is known
        // nor those that must not be vector loops.
        Assert.Contains("CheckedInSpan", computing);
        string[] scalar = ["CheckedBehind", "QuotientsBehind", "RemaindersBehind"];
        Assert.Empty(scalar.Intersect(computing));
        // The vectors hold numbers, so the program needs no exception for other element types.
        Assert.DoesNotContain(ManagedExceptionKind.NotSupported, compiled.Program.ImplicitExceptions);
        Assert.Empty(Vectorized(Compile(assets, assembly, target, optimization,
            new WasmOptimizationOverrides(ConditionalLoopVectorization: ManagedConditionalLoopVectorization.Disabled))));
    }

    // The loops of EntryPoint that compare vectors; a loop without a condition does not. One whose version falls back to its
    // method's twin is in both.
    private static string[] Vectorized(CompilationResult result) =>
        [.. Bodies(result)
            .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.ConditionalLoops.EntryPoint" &&
                method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                {
                    Value:
                    {
                        DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128",
                        Definition.Name: var name,
                    },
                } && (name.StartsWith("Equals", StringComparison.Ordinal) || name.StartsWith("GreaterThan", StringComparison.Ordinal) ||
                    name.StartsWith("LessThan", StringComparison.Ordinal))))
            .Select(static method => method.Method.Definition.Name)
            .Distinct().Order(StringComparer.Ordinal)];

    // The methods of EntryPoint that compute with vectors.
    private static string[] Computing(CompilationResult result) =>
        [.. Bodies(result)
            .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.ConditionalLoops.EntryPoint" &&
                method.Body.Instructions.Any(static instruction =>
                    instruction.Operand is CilOperand.MethodInstance { Value.DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128" }))
            .Select(static method => method.Method.Definition.Name)];

    // A method a query became a loop in is among the constructed ones.
    private static IEnumerable<ManagedMethodBody> Bodies(CompilationResult result) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values);

    private static CompilationResult Compile(
        TestAssets assets, string assembly, WasmTarget target, FinalWasmOptimization optimization, WasmOptimizationOverrides? overrides) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [.. assets.Framework], "NetWasm.Correctness.ConditionalLoops.EntryPoint", "Run", [],
            Target: target, Optimization: optimization, OptimizationOverrides: overrides)
        {
            FeatureSwitches = s_switches,
        });
}

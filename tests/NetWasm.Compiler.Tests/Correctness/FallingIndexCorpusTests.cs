// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that count an index down over spans, lists and arrays, and the queries that search from the end or for an element at an
// index, against desktop .NET, over no, one, two and more elements: from the last element and from further in, by one and by more,
// down to zero and to a number above it; the indexes that do leave the span, at its length, below zero and after the span is cut
// short in the loop, whose exception comes after what the iterations before it did; loops in an expression whose other operand
// waits for them; and predicates that count their calls or throw halfway.
public sealed class FallingIndexCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsThatCountAnIndexDownMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("FallingIndexes", "NetWasm.Correctness.FallingIndexes", Source, [.. Enumerable.Range(0, 6 * 13)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.FallingIndexes;

        public static class EntryPoint
        {
            private static readonly int[] s_lengths = [0, 1, 2, 3, 16, 37];
            private static int s_calls;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Text(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static string Text(int input)
            {
                s_calls = 0;
                var numbers = Numbers(s_lengths[input % 6]);
                var list = new List<int>(numbers);
                return (input / 6) switch
                {
                    0 => Sum(numbers) + " " + SumList(list) + " " + SumArray(numbers) + " " + SumHeld(list),
                    1 => Find(numbers, 3) + " " + Find(numbers, 99) + " " + Hash(numbers),
                    2 => ByTwo(numbers) + " " + FromInside(numbers, numbers.Length) + " " + ToTheSecond(numbers),
                    3 => FromTheLength(numbers),
                    4 => BelowZero(numbers),
                    5 => CutShort(numbers) + " " + Moved(numbers),
                    6 => "" + InExpressions(numbers, list),
                    7 => Pairs(numbers) + " " + Reverse(numbers),
                    8 => Last(list) + " " + Last(numbers) + " " + s_calls,
                    9 => At(list, 0) + " " + At(list, 1) + " " + At(list, 7) + " " + At(list, -1) + " " + s_calls,
                    10 => At(numbers, 0) + " " + At(numbers, 2) + " " + At(numbers, 40) + " " + At(numbers, int.MinValue) + " " + s_calls,
                    11 => Throwing(list, numbers.Length / 2) + " " + Throwing(list, -1),
                    _ => FirstAndLast(list, 2) + " " + FirstAndLast(list, 1000) + " " + s_calls,
                };
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Numbers(int length)
            {
                var numbers = new int[length];
                for (var index = 0; index < length; index++) numbers[index] = index * 7919 % 23 - 9;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(ReadOnlySpan<int> values)
            {
                var sum = 1;
                for (var index = values.Length - 1; index >= 0; index--) sum = unchecked(sum * 3 + values[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumList(List<int> values)
            {
                var sum = 1;
                for (var index = values.Count - 1; index >= 0; index--) sum = unchecked(sum * 3 + values[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumArray(int[] values)
            {
                var sum = 1;
                for (var index = values.Length - 1; index >= 0; index--) sum = unchecked(sum * 3 + values[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumHeld(List<int> values)
            {
                var sum = 1;
                var span = CollectionsMarshal.AsSpan(values);
                for (var index = span.Length - 1; index >= 0; index--) sum = unchecked(sum * 3 + span[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Find(ReadOnlySpan<int> values, int wanted)
            {
                for (var index = values.Length - 1; index >= 0; index--) if (values[index] == wanted) return index;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Hash(ReadOnlySpan<int> values)
            {
                var hash = 0;
                for (var index = values.Length - 1; index > 0; index--) hash = unchecked(hash * 31 + (values[index] ^ values[index - 1]));
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByTwo(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var index = values.Length - 1; index >= 0; index -= 2) sum = unchecked(sum * 5 + values[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromInside(ReadOnlySpan<int> values, int length)
            {
                var sum = length;
                for (var index = values.Length - 3; index >= 0; index--) sum = unchecked(sum * 5 + values[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ToTheSecond(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var index = values.Length - 1; index >= 1; index--) sum = unchecked(sum * 5 + values[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FromTheLength(ReadOnlySpan<int> values)
            {
                var seen = 0;
                try
                {
                    var sum = 0;
                    for (var index = values.Length; index >= 0; index--)
                    {
                        seen++;
                        sum += values[index];
                    }
                    return "sum " + sum;
                }
                catch (IndexOutOfRangeException)
                {
                    return "out of range after " + seen;
                }
            }

            private static int s_seen;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumBelowZero(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var index = values.Length - 1; index >= -1; index--)
                {
                    s_seen = sum;
                    sum = unchecked(sum * 3 + values[index]);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BelowZero(int[] values)
            {
                try
                {
                    return "sum " + SumBelowZero(values);
                }
                catch (IndexOutOfRangeException)
                {
                    return "out of range with " + s_seen;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumCutShort(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var index = values.Length - 1; index >= 0; index--)
                {
                    s_seen = sum;
                    sum = unchecked(sum * 3 + values[index]);
                    if ((sum & 1) == 0) values = values.Slice(0, values.Length / 2);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CutShort(int[] values)
            {
                try
                {
                    return "sum " + SumCutShort(values);
                }
                catch (IndexOutOfRangeException)
                {
                    return "out of range with " + s_seen;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumMoved(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var index = values.Length - 1; index >= 0; index--)
                {
                    s_seen = sum;
                    if ((sum & 3) == 1) index += 2;
                    sum = unchecked(sum * 3 + values[index] + 1);
                    if (index > 1) index -= 3;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Moved(int[] values)
            {
                try
                {
                    return "sum " + SumMoved(values);
                }
                catch (IndexOutOfRangeException)
                {
                    return "out of range with " + s_seen;
                }
            }

            private static int Rising(ReadOnlySpan<int> values, int wanted)
            {
                for (var index = 0; index < values.Length; index++) if (values[index] > wanted) return values[index];
                return -100;
            }

            private static int Falling(ReadOnlySpan<int> values, int wanted)
            {
                for (var index = values.Length - 1; index >= 0; index--) if (values[index] < wanted) return values[index];
                return -100;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long InExpressions(int[] numbers, List<int> list)
            {
                long total = 1;
                total += Rising(numbers, 4) * (Falling(numbers, 0) + total);
                total = total * 3 + Falling(CollectionsMarshal.AsSpan(list), 5) - Rising(CollectionsMarshal.AsSpan(list), 100);
                return total + Rising(numbers, -100) + Falling(numbers, 100);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pairs(ReadOnlySpan<int> values)
            {
                var count = 0;
                for (var left = values.Length - 1; left >= 0; left--)
                {
                    for (var right = values.Length - 1; right >= 0; right--) if (values[left] + values[right] == 3) count += left - right + 1;
                }
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Reverse(ReadOnlySpan<int> values)
            {
                Span<int> reversed = new int[values.Length];
                for (var index = values.Length - 1; index >= 0; index--) reversed[values.Length - 1 - index] = values[index];
                return Sum(reversed) + " " + (reversed.Length == 0 ? 0 : reversed[0]);
            }

            private static bool Odd(int number)
            {
                s_calls++;
                return (number & 1) != 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Last(List<int> list)
            {
                try
                {
                    return (3 + list.Where(number => Odd(number)).Last()) + " " + (5 - list.Last(number => number > 4));
                }
                catch (InvalidOperationException)
                {
                    return "none";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Last(int[] numbers)
            {
                try
                {
                    return (3 + numbers.Where(number => Odd(number)).Last()) + " " + (5 - numbers.LastOrDefault(number => number > 4));
                }
                catch (InvalidOperationException)
                {
                    return "none";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string At(List<int> list, int index)
            {
                try
                {
                    return (index + (long)list.Where(number => Odd(number)).ElementAt(index)) + " " + list.Where(number => Odd(number)).ElementAtOrDefault(index);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return "out of range";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string At(int[] numbers, int index)
            {
                try
                {
                    return (index + (long)numbers.Where(number => Odd(number)).ElementAt(index)) + " " + numbers.Where(number => Odd(number)).ElementAtOrDefault(index);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return "out of range";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throwing(List<int> list, int last)
            {
                var calls = 0;
                try
                {
                    return (1 + list.Where(number => ++calls == last ? throw new InvalidCastException() : number > 100).LastOrDefault()) + " " + calls;
                }
                catch (InvalidCastException)
                {
                    return "thrown after " + calls;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FirstAndLast(List<int> list, int limit)
            {
                try
                {
                    long total = limit;
                    total += list.Where(number => Odd(number)).First() + list.Where(number => number < limit).Last();
                    return total.ToString();
                }
                catch (InvalidOperationException)
                {
                    return "none";
                }
            }
        }
        """;
}

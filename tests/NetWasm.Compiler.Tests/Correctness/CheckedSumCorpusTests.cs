// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Checked sums against desktop, without a condition and with one: of ints into an int, of ints into a long and of longs. A
// handler reads the sum, so an overflow counts as the same only in the same iteration. At every length around a vector's, and
// at each position in turn, one term takes the sum over an end of its range, or over it and back; the sum starts at 0, near
// each end and on both sides of where a long one is certain not to overflow. Longs are small, near 2^61, so that a few of them
// overflow, at the ends of their range, and canceling out. Last, checked values two sums share: the value overflows, not a sum.
public sealed class CheckedSumCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.CheckedSums;

        public static class EntryPoint
        {
            private static readonly long[] Starts =
            [
                0, long.MaxValue - 50, long.MinValue + 50, 1L << 62, (1L << 62) - 1, -(1L << 62), -(1L << 62) - 1,
            ];

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 11; size++)
                {
                    for (var at = 0; at < Math.Max(size, 1); at++)
                    {
                        if (input < 20)
                        {
                            // A small number each, and at one position one past what is left, which the next takes back.
                            foreach (var start in new[] { 0, int.MaxValue - 50, int.MinValue + 50 })
                            {
                                hash = Mix(hash, Ints(input % 10, Numbers(size, at, input < 10 ? 100 : -100), start));
                            }
                            hash = Mix(hash, Ints(input % 10, Numbers(size, at, input < 10 ? int.MaxValue : int.MinValue), 3));
                        }
                        else if (input < 24)
                        {
                            foreach (var start in Starts)
                            {
                                var numbers = Numbers(size, at, input % 2 == 0 ? int.MaxValue : int.MinValue);
                                hash = Mix(hash, input < 22 ? Widened(numbers, start) : WidenedWhere(numbers, start));
                            }
                        }
                        else if (input >= 59)
                        {
                            hash = Mix(hash, Shared(input - 59, size, at));
                        }
                        else
                        {
                            foreach (var start in Starts) hash = Mix(hash, Longs((input - 24) / 5, Terms(size, at, (input - 24) % 5), start));
                        }
                    }
                }
                return hash;
            }

            private static int[] Numbers(int size, int at, int large)
            {
                var numbers = new int[size];
                for (var index = 0; index < size; index++) numbers[index] = index % 3 - 1;
                if (at < size) numbers[at] = large;
                if (at + 1 < size) numbers[at + 1] = large > 0 ? -large : int.MaxValue;
                return numbers;
            }

            private static long[] Terms(int size, int at, int kind)
            {
                var terms = new long[size];
                for (var index = 0; index < size; index++)
                {
                    terms[index] = kind switch
                    {
                        0 => index % 3 - 1,
                        1 => (1L << 61) - index,
                        2 => index - (1L << 61),
                        3 => index % 2 == 0 ? long.MaxValue : long.MinValue + 1,
                        _ => (index % 2 == 0 ? 1L << 58 : -(1L << 58)) + index,
                    };
                }
                if (at < size) terms[at] = kind switch { 0 => 100, 1 => 3, 2 => -3, 3 => long.MinValue, _ => 1L << 59 };
                return terms;
            }

            private static int Ints(int form, int[] numbers, int start) => form switch
            {
                0 => Every(numbers, start),
                1 => Factor(numbers, start),
                2 => Tripled(numbers, start),
                3 => Held(numbers, start),
                4 => AndACount(numbers, start),
                5 => InSpan(numbers, start),
                6 => InList([.. numbers], start),
                7 => FromTheThird(numbers, start),
                8 => Selected(numbers),
                _ => Reversed(numbers, start),
            };

            private static int Longs(int form, long[] terms, long start) => form switch
            {
                0 => EveryLong(terms, start),
                1 => LongsWhere(terms, start),
                2 => TripledLongs(terms, start),
                3 => LongsInSpan(terms, start),
                4 => PlainLongsWhere(terms, start),
                5 => SelectedLongs(terms),
                _ => TwoLongSums(terms, start),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Every(int[] numbers, int sum)
            {
                try
                {
                    foreach (var number in numbers) sum = checked(sum + number);
                    return sum;
                }
                catch (OverflowException) { return Mix(sum, 1); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Factor(int[] numbers, int sum)
            {
                try
                {
                    foreach (var number in numbers) sum = checked(sum + number * 3);
                    return sum;
                }
                catch (OverflowException) { return Mix(sum, 2); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tripled(int[] numbers, int sum)
            {
                try
                {
                    foreach (var number in numbers) sum = checked(sum + unchecked(number * 3));
                    return sum;
                }
                catch (OverflowException) { return Mix(sum, 3); }
            }

            // Throws out of the method: the caller sees no sum.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfHeld(int[] numbers, int sum)
            {
                foreach (var number in numbers)
                {
                    var half = number >> 1;
                    sum = checked(sum + half);
                }
                return sum;
            }

            private static int Held(int[] numbers, int sum)
            {
                try { return SumOfHeld(numbers, sum); }
                catch (OverflowException) { return 4; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AndACount(int[] numbers, int sum)
            {
                int count = 0, bits = 0;
                try
                {
                    foreach (var number in numbers)
                    {
                        count++;
                        sum = checked(sum + number);
                        bits ^= number;
                    }
                    return Mix(Mix(sum, count), bits);
                }
                catch (OverflowException) { return Mix(Mix(sum, count), bits + 5); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InSpan(ReadOnlySpan<int> numbers, int sum)
            {
                try
                {
                    for (var index = 0; index < numbers.Length; index++) sum = checked(sum + numbers[index]);
                    return sum;
                }
                catch (OverflowException) { return Mix(sum, 6); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InList(List<int> numbers, int sum)
            {
                try
                {
                    foreach (var number in numbers) sum = checked(sum + number);
                    return sum;
                }
                catch (OverflowException) { return Mix(sum, 7); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromTheThird(int[] numbers, int sum)
            {
                var index = 2;
                try
                {
                    for (; index < numbers.Length; index++) sum = checked(sum + numbers[index]);
                    return Mix(sum, index);
                }
                catch (OverflowException) { return Mix(sum, -index); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Selected(int[] numbers)
            {
                try { return Mix(numbers.Select(static number => number * 3).Sum(), numbers.Where(static number => number != 0).Select(static number => number + 7).Sum()); }
                catch (OverflowException) { return 8; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Reversed(int[] numbers, int sum)
            {
                try
                {
                    foreach (var number in numbers) sum = checked(number + sum);
                    return sum;
                }
                catch (OverflowException) { return Mix(sum, 9); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Widened(int[] numbers, long start)
            {
                var sum = start;
                try
                {
                    foreach (var number in numbers) sum = checked(sum + number);
                    return Mix(sum, 10);
                }
                catch (OverflowException) { return Mix(sum, 11); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WidenedWhere(int[] numbers, long start)
            {
                var sum = start;
                try
                {
                    foreach (var number in numbers) if (number != 0) sum = checked(sum + unchecked(number * 5));
                    return Mix(sum, 12);
                }
                catch (OverflowException) { return Mix(sum, 13); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EveryLong(long[] terms, long start)
            {
                var sum = start;
                try
                {
                    foreach (var term in terms) sum = checked(sum + term);
                    return Mix(sum, 14);
                }
                catch (OverflowException) { return Mix(sum, 15); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LongsWhere(long[] terms, long start)
            {
                var sum = start;
                try
                {
                    foreach (var term in terms) if (term != 1) sum = checked(sum + term);
                    return Mix(sum, 16);
                }
                catch (OverflowException) { return Mix(sum, 17); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TripledLongs(long[] terms, long start)
            {
                var sum = start;
                try
                {
                    foreach (var term in terms) sum = checked(sum + unchecked(term * 3));
                    return Mix(sum, 18);
                }
                catch (OverflowException) { return Mix(sum, 19); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LongsInSpan(ReadOnlySpan<long> terms, long start)
            {
                var sum = start;
                try
                {
                    foreach (var term in terms) sum = checked(sum + term);
                    return Mix(sum, 20);
                }
                catch (OverflowException) { return Mix(sum, 21); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PlainLongsWhere(long[] terms, long start)
            {
                var sum = start;
                foreach (var term in terms) if (term > 0) sum += term;
                return Mix(sum, 22);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SelectedLongs(long[] terms)
            {
                try { return Mix(terms.Where(static term => term != 0).Select(static term => term - 1).Sum(), 23); }
                catch (OverflowException) { return 24; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoLongSums(long[] terms, long start)
            {
                var sum = start;
                var halves = 0L;
                try
                {
                    foreach (var term in terms)
                    {
                        halves = checked(halves + (term >> 1));
                        sum = checked(sum + term);
                    }
                    return Mix(sum, Mix(halves, 25));
                }
                catch (OverflowException) { return Mix(sum, Mix(halves, 26)); }
            }

            private static int Shared(int form, int size, int at)
            {
                var hash = 27;
                if (form < 6)
                {
                    foreach (var large in new[] { 100, int.MaxValue, int.MinValue, int.MaxValue / 3, int.MinValue / 3 })
                    {
                        var numbers = Numbers(size, at, large);
                        hash = Mix(Mix(hash, SharedInts(form, numbers, 2)), SharedInts(form, numbers, -2));
                    }
                    return hash;
                }
                for (var kind = 0; kind < 5; kind++)
                {
                    var terms = Terms(size, at, kind);
                    hash = Mix(Mix(hash, SharedLongs(form, terms, 7)), SharedLongs(form, terms, -7));
                }
                return hash;
            }

            // The loops themselves have no handler: with one, a value kept in a local keeps them from running in vectors.
            private static int SharedInts(int form, int[] numbers, int more)
            {
                try
                {
                    return form switch
                    {
                        0 => SharedTerm(numbers, more),
                        1 => SharedFactor(numbers, more),
                        2 => SharedTermWhere(numbers, more),
                        3 => SharedFactorWhere(numbers, more),
                        4 => FarIndex(numbers),
                        _ => FarIndexWhere(numbers),
                    };
                }
                catch (OverflowException) { return 28; }
            }

            private static int SharedLongs(int form, long[] terms, long more)
            {
                try { return form == 6 ? SharedLong(terms, more) : SharedLongWhere(terms, more); }
                catch (OverflowException) { return 29; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SharedTerm(int[] numbers, int more)
            {
                int sum = 0, bits = 0;
                foreach (var number in numbers)
                {
                    var term = checked(number + more);
                    sum += term;
                    bits ^= term;
                }
                return Mix(sum, bits);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SharedTermWhere(int[] numbers, int more)
            {
                int sum = 0, bits = 0;
                foreach (var number in numbers)
                {
                    if (number == 0) continue;
                    var term = checked(number + more);
                    sum += term;
                    bits ^= term;
                }
                return Mix(sum, bits);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SharedFactor(int[] numbers, int more)
            {
                int sum = 0, bits = 0;
                foreach (var number in numbers)
                {
                    var term = checked(more + number * 3);
                    sum += term;
                    bits ^= term;
                }
                return Mix(sum, bits);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SharedFactorWhere(int[] numbers, int more)
            {
                int sum = 0, bits = 0;
                foreach (var number in numbers)
                {
                    if (number == 0) continue;
                    var term = checked(more + number * 3);
                    sum += term;
                    bits ^= term;
                }
                return Mix(sum, bits);
            }

            // The index overflows from the seventh element on.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FarIndex(int[] numbers)
            {
                int sum = 0, bits = 0, indices = 0;
                for (var index = 0; index < numbers.Length; index++)
                {
                    var far = checked(index + 2147483642);
                    bits ^= numbers[index];
                    sum += far;
                    indices ^= far;
                }
                return Mix(Mix(sum, bits), indices);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FarIndexWhere(int[] numbers)
            {
                int sum = 0, bits = 0, indices = 0;
                for (var index = 0; index < numbers.Length; index++)
                {
                    if (numbers[index] == 0) continue;
                    var far = checked(index + 2147483642);
                    bits ^= numbers[index];
                    sum += far;
                    indices ^= far;
                }
                return Mix(Mix(sum, bits), indices);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SharedLong(long[] terms, long more)
            {
                long sum = 0, bits = 0;
                foreach (var term in terms)
                {
                    var value = checked(term + more);
                    sum += value;
                    bits ^= value;
                }
                return Mix(sum, Mix(bits, 0));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SharedLongWhere(long[] terms, long more)
            {
                long sum = 0, bits = 0;
                foreach (var term in terms)
                {
                    if (term == 0) continue;
                    var value = checked(term + more);
                    sum += value;
                    bits ^= value;
                }
                return Mix(sum, Mix(bits, 0));
            }

            private static int Mix(long hash, int value) => unchecked((int)(hash ^ (hash >> 32)) * 31 + value);
        }
        """;

    // O0 keeps the loops, which the vector form must agree with.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CheckedSumsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("CheckedSums" + optimization, "NetWasm.Correctness.CheckedSums", Source, [.. Enumerable.Range(0, 67)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheSumsRunInVectors(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("CheckedSums" + optimization, Source);

        var program = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.CheckedSums.EntryPoint", "Run", [], Optimization: optimization)).Program;

        string[] vectorized = [.. program.Methods.Values
            .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.CheckedSums.EntryPoint" &&
                method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                {
                    Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "LoadUnsafe" },
                }))
            .Select(static method => method.Method.Definition.Name).Distinct().Order(StringComparer.Ordinal)];
        // Not the shared values', whose vectors would lose the check.
        const string Expected = "AndACount, Every, EveryLong, Factor, FromTheThird, InList, InSpan, LongsInSpan, LongsWhere, PlainLongsWhere, Reversed, " +
            "SumOfHeld, Tripled, TripledLongs, TwoLongSums, Widened, WidenedWhere";
        var actual = string.Join(", ", vectorized);
        Assert.True(Expected == actual, "vectorized: " + actual);
    }
}

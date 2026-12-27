// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that keep a value in a local for one iteration, against desktop, at every length around a vector's: read once, twice
// and by another such value, ahead of a condition and behind it, stored into an array and summed, checked and not. Then the
// loops whose local passes something on: read behind the loop, by the next iteration or through a reference, written by some
// iterations only or twice in each, or too narrow for the value. Last, values nothing reads whose computation throws.
public sealed class IterationValueCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.IterationValues;

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 18; size++)
                {
                    foreach (var seed in new[] { 1, 40503, 1 << 28 })
                    {
                        var values = new int[size];
                        for (var index = 0; index < size; index++) values[index] = unchecked((index + 3) * seed * (index % 3 == 1 ? -1 : 1));
                        hash = unchecked(hash * 31 + Outcome(input, values, seed == 1 ? 8 : 0));
                    }
                }
                return hash;
            }

            private static int Outcome(int input, int[] values, int limit)
            {
                s_last = 5;
                try
                {
                    var result = input switch
                    {
                        0 => Condition(values, limit),
                        1 => Checked(values, limit),
                        2 => Matched(values, limit),
                        3 => Chained(values, limit),
                        4 => Squares(values),
                        5 => Stored(values),
                        6 => StoredTwice(values),
                        7 => Spans(values, limit),
                        8 => Lists([.. values], limit),
                        9 => Behind(values, limit),
                        10 => Next(values, limit),
                        11 => Addressed(values, limit),
                        12 => Sometimes(values, limit),
                        13 => Twice(values, limit),
                        14 => Narrow(values, limit),
                        15 => Quotient(values, limit),
                        16 => PastTheEnd(values, limit),
                        17 => Shared(values, limit),
                        18 => Handled(values, limit),
                        19 => (int)Doubles(values),
                        _ => Unsigned(values, limit),
                    };
                    return unchecked(result * 7 + s_last);
                }
                catch (OverflowException)
                {
                    return -1;
                }
                catch (DivideByZeroException)
                {
                    return -2;
                }
                catch (IndexOutOfRangeException)
                {
                    return -3;
                }
            }

            private static int s_last;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Condition(int[] values, int limit)
            {
                var sum = 0;
                for (var index = 0; index < values.Length; index++)
                {
                    var tripled = unchecked(values[index] * 3);
                    if (tripled > limit) sum = unchecked(sum + tripled);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Checked(int[] values, int limit)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    if (value > limit)
                    {
                        var moved = unchecked(value * 5 - 7);
                        checked { sum += moved; }
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Matched(int[] values, int limit)
            {
                var (sum, count) = (0, 0);
                foreach (var value in values)
                {
                    if (value > limit)
                    {
                        var copy = value;
                        sum = unchecked(sum + (copy ^ 21));
                        count++;
                    }
                }
                return unchecked(sum * 31 + count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Chained(int[] values, int limit)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    var first = unchecked(value + 9);
                    var second = unchecked(first * first);
                    var third = unchecked(second - first);
                    if (third > limit) sum = unchecked(sum + (third ^ second));
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Squares(int[] values)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    var square = unchecked(value * value);
                    sum = unchecked(sum + (square ^ (square >> 3)));
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Stored(int[] values)
            {
                var results = new int[values.Length];
                for (var index = 0; index < results.Length; index++)
                {
                    var less = unchecked(values[index] - index);
                    results[index] = unchecked(less * less + less);
                }
                return Hash(results);
            }

            // The value is of the element before the first store changes it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredTwice(int[] values)
            {
                var results = new int[values.Length];
                for (var index = 0; index < values.Length; index++)
                {
                    var doubled = unchecked(values[index] * 2 + 1);
                    values[index] = index;
                    results[index] = doubled;
                }
                return unchecked(Hash(results) * 31 + Hash(values));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Spans(ReadOnlySpan<int> values, int limit)
            {
                var sum = 0;
                for (var index = 0; index < values.Length; index++)
                {
                    var tripled = unchecked(values[index] * 3);
                    if (tripled > limit) sum = unchecked(sum + tripled * values[index]);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lists(List<int> values, int limit)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    var tripled = unchecked(value * 3);
                    if (tripled > limit) checked { sum += tripled; }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Behind(int[] values, int limit)
            {
                var (sum, tripled) = (0, 11);
                foreach (var value in values)
                {
                    tripled = unchecked(value * 3);
                    if (tripled > limit) sum = unchecked(sum + tripled);
                }
                return unchecked(sum * 31 + tripled);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Next(int[] values, int limit)
            {
                var (sum, before) = (0, 4);
                foreach (var value in values)
                {
                    if (value > limit) sum = unchecked(sum + before);
                    before = unchecked(value * 3);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Addressed(int[] values, int limit)
            {
                var (sum, tripled) = (0, 6);
                ref var last = ref tripled;
                foreach (var value in values)
                {
                    tripled = unchecked(value * 3);
                    if (tripled > limit) sum = unchecked(sum + tripled);
                }
                s_last = last;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sometimes(int[] values, int limit)
            {
                var (sum, tripled) = (0, 2);
                foreach (var value in values)
                {
                    if (value > limit) tripled = unchecked(value * 3);
                    sum = unchecked(sum + tripled);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(int[] values, int limit)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    var changed = unchecked(value * 3);
                    if (changed > limit) sum = unchecked(sum + changed);
                    changed = unchecked(value * 5);
                    sum = unchecked(sum + changed);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Narrow(int[] values, int limit)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    var low = unchecked((short)(value * 3));
                    if (low > limit) sum = unchecked(sum + low);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Quotient(int[] values, int limit)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    var unread = 100 / (value - 15);
                    if (value > limit) sum = unchecked(sum + value);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastTheEnd(int[] values, int limit)
            {
                var sum = 0;
                for (var index = 0; index < values.Length; index++)
                {
                    var after = unchecked(values[index + (values.Length > 9 ? 1 : 0)] * 3);
                    var unread = unchecked(values[index] + after);
                    if (values[index] > limit) sum = unchecked(sum + values[index]);
                }
                return sum;
            }

            // Two loops the C# compiler may give one local for both values.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Shared(int[] values, int limit)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    var tripled = unchecked(value * 3);
                    if (tripled > limit) sum = unchecked(sum + tripled);
                }
                foreach (var value in values)
                {
                    var less = unchecked(value - 3);
                    if (less > limit) sum = unchecked(sum ^ less);
                    sum = unchecked(sum + 1);
                }
                return sum;
            }

            // What the loop leaves in its locals where an addition overflows, a handler reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Handled(int[] values, int limit)
            {
                var (sum, tripled) = (0, 1);
                try
                {
                    foreach (var value in values)
                    {
                        tripled = unchecked(value * 3);
                        if (tripled > limit) checked { sum += tripled; }
                    }
                }
                catch (OverflowException)
                {
                    return unchecked(sum * 31 + tripled);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double Doubles(int[] values)
            {
                var (halves, results) = (new double[values.Length], new double[values.Length]);
                for (var index = 0; index < halves.Length; index++) halves[index] = values[index] * 0.5;
                for (var index = 0; index < results.Length; index++)
                {
                    var moved = halves[index] + 0.25;
                    results[index] = moved * moved;
                }
                var sum = 0.0;
                foreach (var result in results) sum += result % 1000;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Unsigned(int[] values, int limit)
            {
                uint sum = 0;
                foreach (var value in values)
                {
                    var bits = unchecked((uint)value * 3);
                    if (bits > (uint)limit) sum = unchecked(sum + bits);
                }
                return unchecked((int)sum);
            }

            private static int Hash(int[] values)
            {
                var hash = 3;
                foreach (var value in values) hash = unchecked(hash * 31 + value);
                return hash;
            }
        }
        """;

    // O0 keeps the loops, which the vector form must agree with.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ValuesOfOneIterationMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("IterationValues" + optimization, "NetWasm.Correctness.IterationValues", Source, [.. Enumerable.Range(0, 21)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void OnlyValuesThatStayInTheirIterationRunInVectors(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("IterationValues" + optimization, Source);

        var program = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.IterationValues.EntryPoint", "Run", [], Optimization: optimization)).Program;

        string[] vectorized = [.. program.Methods.Values
            .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.IterationValues.EntryPoint" &&
                method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                {
                    Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "LoadUnsafe" },
                }))
            .Select(static method => method.Method.Definition.Name).Distinct().Order(StringComparer.Ordinal)];
        // Not StoredTwice, whose value is of an element the loop then overwrites, nor PastTheEnd, whose index is no constant away
        // from the counter; and of Shared the first loop only.
        const string Expected = "Chained, Checked, Condition, Doubles, Lists, Matched, Shared, Spans, Squares, Stored, Unsigned";
        var actual = string.Join(", ", vectorized);
        Assert.True(Expected == actual, "vectorized: " + actual);
    }
}

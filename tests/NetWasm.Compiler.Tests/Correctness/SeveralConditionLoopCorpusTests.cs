// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops with several conditions against desktop. A vector tests them all for every element, where the program tests a later one
// only where those ahead of it hold. Each value stops at another condition, and the match is at every position of every length up
// to 21. Behind the first condition there is also what must run only where it holds, or be shown to do no harm: an element of a
// shorter array or through a reference, an array or an object that is not there, a division, a checked addition, a call, a
// store and a sum.
public sealed class SeveralConditionLoopCorpusTests(CorrectnessTestRunner runner)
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

        namespace NetWasm.Correctness.SeveralConditions;

        public static class EntryPoint
        {
            private const int Longest = 21;
            private static int s_calls;

            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= Longest; size++)
                {
                    // At -1 nothing meets every condition.
                    for (var at = -1; at < size; at++)
                    {
                        var values = Values(size, at);
                        hash = Mix(hash, input switch
                        {
                            0 => Mix(SumBetween(values, 10, 50), CountBetween(values, 10, 50)),
                            1 => Mix(CountOdd(values, 10), SumOfThree(values)),
                            2 => Mix(IndexBetween(values, 10, 50), ValueBetween(values, 10, 50)),
                            3 => Mix(CountUnsigned([.. values.Select(value => (uint)value)]), IndexOfLong([.. values.Select(value => value * 3_000_000_000L)])),
                            4 => Floats([.. values.Select(Number)]),
                            5 => Doubles([.. values.Select(value => (double)Number(value))]),
                            6 => Queries(new List<int>(values)),
                            7 => TwoArrays(values, at),
                            8 => PastTheEnd(values),
                            9 => Objects(values),
                            10 => CountQuotients(values),
                            11 => Checked(values, at),
                            12 => Calls(values),
                            13 => Mix(LastSeen(values), SumBetweenConditions(values)),
                            14 => Mix(OneOf(values), HeldBetween(values)),
                            15 => size == Longest && at < 1 ? References(values) : 0,
                            16 => Spans(values),
                            _ => 0,
                        });
                    }
                }
                return hash;
            }

            // Below 10, over 50 or even, and an odd one between them at `at` and, two further on, another.
            private static int[] Values(int size, int at)
            {
                int[] others = [-3, 0, 7, 51, 12, 1000, int.MinValue, int.MaxValue, 48];
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = others[(index * 5 + at + 1) % others.Length];
                if (at >= 0) data[at] = 11 + 2 * (at % 19);
                if (at >= 0 && at + 2 < size) data[at + 2] = 33;
                return data;
            }

            private static float Number(int value) => value switch { int.MinValue => float.NaN, int.MaxValue => float.PositiveInfinity, _ => value };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumBetween(int[] values, int low, int high)
            {
                var sum = 0;
                foreach (var value in values) if (value > low && value < high && (value & 1) != 0) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountBetween(int[] values, int low, int high)
            {
                var count = 0;
                for (var i = 0; i < values.Length; i++) if (values[i] >= low && values[i] <= high) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountOdd(int[] values, int limit)
            {
                var count = 0;
                foreach (var value in values) if ((value & 1) != 0 && value > limit) count++;
                return count;
            }

            // Two sums of what meets three conditions, tested by an if inside an if.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfThree(int[] values)
            {
                var (sum, count) = (0, 0);
                foreach (var value in values)
                {
                    if (value > 10)
                    {
                        if (value < 50 && value != 12) { sum ^= value * 3; count++; }
                    }
                }
                return Mix(sum, count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexBetween(int[] values, int low, int high)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > low && values[i] < high) return i;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ValueBetween(int[] values, int low, int high)
            {
                foreach (var value in values) if (value > low && value < high && (value & 1) != 0) return value;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountUnsigned(uint[] values)
            {
                var count = 0;
                foreach (var value in values) if (value > 10u && value < 0x9000_0000u) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOfLong(long[] values)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > 30_000_000_000L && values[i] < 150_000_000_000L) return i;
                return -1;
            }

            private static int Floats(float[] values) => Mix(IndexOfFloat(values), IndexOfFloatNotOver(values));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOfFloat(float[] values)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] > 10f && values[i] < 50f) return i;
                return -1;
            }

            // Both hold for NaN.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOfFloatNotOver(float[] values)
            {
                for (var i = 0; i < values.Length; i++) if (!(values[i] <= 1000f) && !(values[i] > 5000f)) return i;
                return -1;
            }

            private static int Doubles(double[] values) => IndexOfDouble(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOfDouble(double[] values)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] != 12d && !(values[i] < 13d) && values[i] <= 47d) return i;
                return -1;
            }

            private static int Queries(List<int> list)
            {
                var hash = Mix(CountOfQuery(list, 10), SumOfQueries(list, 10, 50));
                try { hash = Mix(hash, SumOfQuery(list)); }
                catch (OverflowException) { hash = Mix(hash, 1); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountOfQuery(List<int> values, int limit) => values.Where(value => (value & 1) != 0 && value > limit).Count();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfQueries(List<int> values, int low, int high) => values.Where(value => value > low).Where(value => value < high).Sum();

            // Two of the largest numbers overflow.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfQuery(List<int> values) => values.Where(value => value > 50 && value != 1000).Sum();

            // The second array is as long, shorter, or not there, which only an element that meets the first condition shows.
            private static int TwoArrays(int[] values, int at)
            {
                var hash = 17;
                foreach (var others in (int[][])[values, values[..Math.Max(at, 0)], null!])
                {
                    try { hash = Mix(hash, SumOfBoth(values, others)); }
                    catch (IndexOutOfRangeException) { hash = Mix(hash, 1); }
                    catch (NullReferenceException) { hash = Mix(hash, 2); }
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfBoth(int[] values, int[] others)
            {
                var sum = 0;
                for (var i = 0; i < values.Length; i++) if (values[i] > 10 && others[i] < 50) sum += values[i];
                return sum;
            }

            private static int PastTheEnd(int[] values) =>
                Mix(Mix(CountWithin(values, values.Length + 9, 10), CountWithinLimit(values, values.Length, values.Length + 9)), CountWithinLimit(values, values.Length - 5, values.Length));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountWithin(int[] values, int end, int limit)
            {
                var count = 0;
                for (var i = 0; i < end; i++) if (i < values.Length && values[i] > limit) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountWithinLimit(int[] values, int limit, int end)
            {
                var count = 0;
                for (var i = 0; i < end; i++) if (i < limit && values[i] > 10) count++;
                return count;
            }

            private sealed class Bound { public int Value; }

            private static int Objects(int[] values) => Mix(CountUnder(values, null), CountUnder(values, new Bound { Value = 50 }));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountUnder(int[] values, Bound? bound)
            {
                var count = 0;
                foreach (var value in values) if (bound != null && value < bound.Value) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountQuotients(int[] values)
            {
                var count = 0;
                foreach (var value in values) if (value != 0 && 1000 / value > 20) count++;
                return count;
            }

            private static int Checked(int[] values, int at)
            {
                var hash = 17;
                try { hash = Mix(hash, CountNear(values)); }
                catch (OverflowException) { hash = Mix(hash, 1); }
                try { hash = Mix(hash, CountNearFirst(values)); }
                catch (OverflowException) { hash = Mix(hash, 2); }
                foreach (var start in (int[])[0, int.MaxValue - 20, int.MaxValue - 100])
                {
                    try { SumChecked(values, start, ref hash); }
                    catch (OverflowException) { hash = Mix(hash, 3); }
                }
                return hash;
            }

            // The first condition keeps the largest number from the addition.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountNear(int[] values)
            {
                var count = 0;
                foreach (var value in values) if (value < 1000 && checked(value + 5) > 15) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountNearFirst(int[] values)
            {
                var count = 0;
                foreach (var value in values) if (checked(value + 5) > 15 && value < 50) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SumChecked(int[] values, int sum, ref int hash)
            {
                foreach (var value in values) if (value > 10 && value < 50) sum = checked(sum + value);
                hash = Mix(hash, sum);
            }

            private static int Calls(int[] values)
            {
                s_calls = 0;
                return Mix(CountSeen(values), s_calls);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountSeen(int[] values)
            {
                var count = 0;
                foreach (var value in values) if (value > 10 && Seen(value) < 50) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Seen(int value) { s_calls++; return value; }

            // The last value that met the first condition.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LastSeen(int[] values)
            {
                var (last, count) = (0, 0);
                foreach (var value in values) if (value > 10 && (last = value) < 50) count++;
                return Mix(last, count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumBetweenConditions(int[] values)
            {
                var (sum, count) = (0, 0);
                foreach (var value in values)
                {
                    if (value <= 10) continue;
                    sum += value;
                    if (value < 50) count++;
                }
                return Mix(sum, count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneOf(int[] values)
            {
                var count = 0;
                foreach (var value in values) if (value > 10 && (value < 50 || value == 1000)) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HeldBetween(int[] values)
            {
                var sum = 0;
                foreach (var value in values)
                {
                    if (value <= 10) continue;
                    var tripled = value * 3 + 1;
                    if (tripled > 150 || tripled < 0) continue;
                    sum += tripled;
                }
                return sum;
            }

            // The first condition holds for fewer iterations than the loop makes.
            private static int References(int[] values)
            {
                ref var first = ref MemoryMarshal.GetArrayDataReference(values);
                const int Iterations = 40_000_000;
                return Mix(Mix(CountThroughReference(ref first, values.Length, Iterations), SumThroughReference(ref first, values.Length, Iterations)),
                    Mix(CountTwiceThroughReference(ref first, values.Length), SumOfSpan(values, Iterations)));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountThroughReference(ref int first, int length, int end)
            {
                var count = 0;
                for (var i = 0; i < end; i++) if (i < length && Unsafe.Add(ref first, i) > 10) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumThroughReference(ref int first, int length, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) if (i < length) sum += Unsafe.Add(ref first, i);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountTwiceThroughReference(ref int first, int end)
            {
                var count = 0;
                for (var i = 0; i < end; i++) if (Unsafe.Add(ref first, i) > 10 && Unsafe.Add(ref first, i) < 50) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfSpan(ReadOnlySpan<int> values, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) if ((uint)i < (uint)values.Length) sum += values[i];
                return sum;
            }

            private static int Spans(int[] values) => Mix(CountInSpan(values), CountInSpanByIndex(values, values.Length));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountInSpan(ReadOnlySpan<int> values)
            {
                var count = 0;
                foreach (var value in values) if (value > 10 && value < 50) count++;
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountInSpanByIndex(ReadOnlySpan<int> values, int end)
            {
                var count = 0;
                for (var i = 0; i < end; i++) if (values[i] > 10 && values[i] < 50) count++;
                return count;
            }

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
    public void LoopsWithSeveralConditionsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("SeveralConditionLoopCorpus" + optimization, "NetWasm.Correctness.SeveralConditions", Source, [.. Enumerable.Range(0, 17)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            FeatureSwitches = s_switches,
        });

    // The others do between their conditions, or behind the first, what only an element that meets it may do, as CountOfQuery
    // reads the limit its lambda captured, or test an either-or.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ConditionsThatDoNothingElseAreTestedInVectors(FinalWasmOptimization optimization)
    {
        string[] vectors =
        [
            "CountBetween", "CountInSpan", "CountInSpanByIndex", "CountOdd", "CountTwiceThroughReference", "CountUnsigned", "CountWithinLimit",
            "HeldBetween", "IndexBetween", "IndexOfDouble", "IndexOfFloat", "IndexOfFloatNotOver", "IndexOfLong", "SumBetween", "SumChecked", "SumOfBoth",
            "SumOfQueries", "SumOfQuery", "SumOfSpan", "SumOfThree", "ValueBetween",
        ];
        string[] scalar =
        [
            "CountNear", "CountNearFirst", "CountOfQuery", "CountQuotients", "CountSeen", "CountThroughReference", "CountUnder", "CountWithin", "LastSeen", "OneOf",
            "SumBetweenConditions", "SumThroughReference",
        ];
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assets.CompileOptimizedSource("SeveralConditions" + optimization, Source), [.. assets.Framework], "NetWasm.Correctness.SeveralConditions.EntryPoint", "Run", [],
            Optimization: optimization)
        {
            FeatureSwitches = s_switches,
        });

        // A method a query became a loop in is among the constructed ones.
        var bodies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.DeclaringType.FullName == "NetWasm.Correctness.SeveralConditions.EntryPoint").ToArray();
        var missing = vectors.Concat(scalar).Except(bodies.Select(static body => body.Method.Definition.Name)).ToArray();
        Assert.True(missing.Length == 0, "not in the program: " + string.Join(", ", missing));
        var actual = string.Join(", ", bodies.Where(static body => body.Body.Instructions.Any(static instruction =>
                instruction.Operand is CilOperand.MethodInstance { Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "LoadUnsafe" } }))
            .Select(static body => body.Method.Definition.Name).Distinct().Order(StringComparer.Ordinal));
        Assert.True(string.Join(", ", vectors.Order(StringComparer.Ordinal)) == actual, "vectors: " + actual);
    }
}

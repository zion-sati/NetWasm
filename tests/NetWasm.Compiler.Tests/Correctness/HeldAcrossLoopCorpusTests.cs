// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Expressions whose earlier operands wait while an inlined method's loop runs, against desktop .NET: one value and several, of every
// kind; loops over spans, their default and an empty one among them, over arrays, lists and strings, forward, backward and one in
// another; the loop's result in an argument, a condition and a return; an operand that throws, one with an effect ahead of the
// loop, and an index past the span's end.
public sealed class HeldAcrossLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ValuesHeldAcrossAnInlinedLoopMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("HeldAcrossLoop", "NetWasm.Correctness.HeldAcrossLoop", Source, [.. Enumerable.Range(0, 5 * 14)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.HeldAcrossLoop;

        public struct Pair(int first, string second)
        {
            public int First = first;
            public string Second = second;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static string Join(Pair pair, int number) => pair.First + pair.Second + number;
        }

        public static class EntryPoint
        {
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
                ReadOnlySpan<int> values = (input % 5) switch
                {
                    0 => default,
                    1 => Array.Empty<int>(),
                    2 => new[] { 7 },
                    3 => new[] { 1, 2, 3 },
                    _ => new[] { 1, 0, 2, 3, 9, 4, 11, 3, 8, 2, 5, 1, 6, 3, 2, 1, 0, 14 },
                };
                return (input / 5) switch
                {
                    0 => Held(values, 10) + "",
                    1 => Several(values, 3, 1L << 40, 0.5, 2.25f) + "",
                    2 => Reference(values, "held"),
                    3 => Struct(values, new(5, "pair")),
                    4 => Address(values),
                    5 => Backward(values, 7) + "",
                    6 => Nested(values, 100) + "",
                    7 => Twice(values, 3) + "",
                    8 => Argument(values, 4),
                    9 => Condition(values, 3),
                    10 => Effect(values) + " " + s_calls,
                    11 => Throws(values),
                    12 => Containers(values, 6) + "",
                    _ => Characters(values.Length, 1000) + "",
                };
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int First(ReadOnlySpan<int> values)
            {
                for (var index = 0; index < values.Length; index++) if (values[index] > 3) return values[index];
                return -1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Last(ReadOnlySpan<int> values)
            {
                for (var index = values.Length - 1; index >= 0; index--) if (values[index] > 3) return values[index];
                return -1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int FirstPair(ReadOnlySpan<int> values)
            {
                for (var left = 0; left < values.Length; left++)
                {
                    for (var right = 0; right < values.Length; right++) if (values[left] == values[right] + 5) return left * 50 + right;
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Past(ReadOnlySpan<int> values)
            {
                for (var index = 0; index <= values.Length; index++) if (values[index] > 12) return values[index];
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Held(ReadOnlySpan<int> values, int other) => other * First(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double Several(ReadOnlySpan<int> values, int number, long wide, double real, float small) =>
                number + (wide - (real * (small + First(values))));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Reference(ReadOnlySpan<int> values, string text) => string.Concat(text, (object)First(values));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Struct(ReadOnlySpan<int> values, Pair pair) => Pair.Join(pair, First(values));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Store(ref int target, int value) => target += value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Address(ReadOnlySpan<int> values)
            {
                var target = 20;
                Store(ref target, First(values));
                return target + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Backward(ReadOnlySpan<int> values, int other) => other - Last(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(ReadOnlySpan<int> values, int other) => other - FirstPair(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(ReadOnlySpan<int> values, int other) => other * (First(values) - other * Last(values));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Join(int first, int second, int third) => first + "," + second + "," + third;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Argument(ReadOnlySpan<int> values, int other) => Join(other, First(values), Last(values));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Condition(ReadOnlySpan<int> values, int other) => other + 2 > First(values) ? "above" : "below";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Call() => ++s_calls;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Effect(ReadOnlySpan<int> values) => Call() * First(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Divided(ReadOnlySpan<int> values, int by) => 100 / by + Past(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throws(ReadOnlySpan<int> values)
            {
                var text = "";
                for (var by = 0; by < 2; by++)
                {
                    try
                    {
                        text += Divided(values, by);
                    }
                    catch (DivideByZeroException)
                    {
                        text += "zero ";
                    }
                    catch (IndexOutOfRangeException)
                    {
                        text += "past";
                    }
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int First(int[] values)
            {
                for (var index = 0; index < values.Length; index++) if (values[index] > 3) return values[index];
                return -1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int First(List<int> values)
            {
                foreach (var value in values) if (value > 3) return value;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArrayHeld(int[] values, int other) => other * First(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ListHeld(List<int> values, int other) => other * First(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ListSpan(List<int> values, int other) => other * First(CollectionsMarshal.AsSpan(values));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Containers(ReadOnlySpan<int> values, int other)
            {
                var array = values.ToArray();
                return ArrayHeld(array, other) + 3 * ListHeld([.. array], other) + 5 * ListSpan([.. array], other);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Space(string text)
            {
                for (var index = 0; index < text.Length; index++) if (text[index] == ' ') return index;
                return -1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Space(ReadOnlySpan<char> text)
            {
                for (var index = 0; index < text.Length; index++) if (text[index] == ' ') return index;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Characters(int length, int other)
            {
                var text = new string('x', length) + (length > 1 ? " y" : "");
                return other * Space(text) + (other - Space(text.AsSpan()));
            }
        }
        """;
}

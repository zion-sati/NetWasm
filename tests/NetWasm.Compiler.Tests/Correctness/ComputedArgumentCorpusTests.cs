// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A struct argument with an argument after it that is computed on several paths: the struct is loaded once that one is made,
// except where making it changes the struct. And references that a method gives back through ref and out parameters.
public sealed class ComputedArgumentCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    public void ArgumentsKeepTheirOrder(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("ComputedArguments", "NetWasm.Correctness.ComputedArguments", Source, [.. Enumerable.Range(0, 28)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ReportAllMismatches = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ComputedArguments;

        public struct Pair
        {
            public int First;
            public string Second;

            public Pair(int first, string second)
            {
                First = first;
                Second = second;
            }

            public override string ToString() => First + Second;
        }

        public class Shape
        {
            public string Name;
            public virtual string Describe() => "shape " + Name;
        }

        public sealed class Circle : Shape
        {
            public override string Describe() => "circle " + Name;
        }

        public static class EntryPoint
        {
            private static readonly List<string> s_log = new();

            public static int Run(int input)
            {
                s_log.Clear();
                int seed = input / 14;
                var pair = new Pair(input, "p" + seed);
                string text = (input % 14) switch
                {
                    0 => Chosen(pair, seed),
                    1 => Coalesced(pair, seed == 0 ? null : "given"),
                    2 => Lambda(pair, seed),
                    3 => TwoStructs(pair, new Pair(seed, "q"), seed),
                    4 => ChangedMeanwhile(pair, seed),
                    5 => ChangedByReference(pair, seed),
                    6 => Assigned(pair, seed),
                    7 => InALoop(pair, seed + 3),
                    8 => Spans("some characters".AsSpan(seed), seed),
                    9 => Constructed(pair, seed),
                    10 => Given(seed),
                    11 => Changed(seed),
                    12 => Virtual(seed),
                    _ => Failing(pair, seed),
                };
                int hash = 17;
                foreach (char character in text + string.Join("|", s_log)) hash = hash * 31 + character;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Take(Pair pair, int number) => pair + ":" + number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Take(Pair pair, string text) => pair + ":" + text;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Take(Pair pair, Pair other, long number) => pair + ":" + other + ":" + number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Take(Pair pair, Func<int, int> change) => pair + ":" + change(pair.First);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Logged(int value)
            {
                s_log.Add("made " + value);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Chosen(Pair pair, int seed) =>
                Take(pair, seed == 0 ? Logged(3) : pair.First) + Take(new Pair(pair.First + 1, pair.Second), seed > 0 ? "yes" : "no");

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Coalesced(Pair pair, string text) => Take(pair, text ?? "none");

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Lambda(Pair pair, int seed) =>
                Take(pair, static number => number * 3) + (seed == 0 ? "" : Take(pair, number => number + seed)) + Take(pair, static number => -number);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoStructs(Pair pair, Pair other, int seed) =>
                Take(pair, other, seed == 0 ? 5L : Logged(seed)) + Take(other, seed == 0 ? pair : other, 7);

            // The struct's old value goes to the call: it is on the stack before the assignment runs.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedMeanwhile(Pair pair, int seed) => Take(pair, seed == 0 ? (pair.First = 100) : (pair = new Pair(200, "new")).First) + pair;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Change(ref Pair pair, int first)
            {
                pair.First = first;
                pair.Second += "!";
                return first * 2;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedByReference(Pair pair, int seed) => Take(pair, seed == 0 ? Change(ref pair, 7) : 1) + pair;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Assigned(Pair pair, int seed)
            {
                Pair other = default;
                string text = Take(pair, seed == 0 ? (other = pair).First : 4);
                pair.First++;
                return text + Take(other, seed > 0 ? 1 : 2) + pair;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop(Pair pair, int count)
            {
                string text = "";
                for (int index = 0; index < count; index++)
                {
                    text += Take(pair, index % 2 == 0 ? index : Logged(index));
                    pair = new Pair(pair.First + index, pair.Second);
                }

                return text;
            }

            private static int Sum(ReadOnlySpan<char> text, int start, int step)
            {
                int sum = text.Length;
                for (int index = start; index < text.Length; index += step) sum = sum * 7 + text[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Spans(ReadOnlySpan<char> text, int seed) =>
                (Sum(text, seed == 0 ? 1 : 2, seed > 0 ? 3 : 1) + Sum(text[1..], 0, text.IsEmpty ? 1 : 2)).ToString();

            private sealed class Holder
            {
                public readonly string Text;

                public Holder(Pair pair, string text) => Text = pair + text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Constructed(Pair pair, int seed) => new Holder(pair, seed == 0 ? "zero" : null ?? "one").Text;

            private static bool TryGive(int seed, out string text, out Shape shape)
            {
                shape = seed == 0 ? new Circle { Name = "a" } : new Shape { Name = "b" };
                text = seed == 0 ? "first" : string.Concat("second", seed.ToString());
                return seed == 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Given(int seed)
            {
                bool found = TryGive(seed, out string text, out Shape shape);
                return found + text + shape.Describe();
            }

            private static void Exchange(ref string first, ref string second)
            {
                string old = first;
                first = second ?? "nothing";
                second = old.Length > 3 ? old : first;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(int seed)
            {
                string first = seed == 0 ? "abc" : "abcdef", second = seed == 0 ? null : "x";
                for (int index = 0; index < 3; index++) Exchange(ref first, ref second);
                return first + "," + second;
            }

            private static string Replace(ref Shape shape, Shape other)
            {
                string before = shape.Describe();
                shape = other ?? shape;
                return before;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Virtual(int seed)
            {
                Shape shape = new Circle { Name = "c" };
                string text = Replace(ref shape, seed == 0 ? null : new Shape { Name = "d" });
                GC.Collect();
                return text + Replace(ref shape, new Circle { Name = "e" }) + shape.Describe();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Fail(int seed) => seed == 0 ? throw new InvalidOperationException("failed") : seed;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Failing(Pair pair, int seed)
            {
                try
                {
                    return Take(pair, pair.First > 5 ? Fail(seed) : 1);
                }
                catch (InvalidOperationException exception)
                {
                    return Take(pair, exception.Message.Length > 100 ? "" : exception.Message);
                }
            }
        }
        """;
}

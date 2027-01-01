// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Structs that several paths choose from: passed to a call beside other arguments, stored, returned, read, and chosen again in a loop.
public sealed class ChosenStructCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    public void TheChosenStructArrives(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("ChosenStructs", "NetWasm.Correctness.ChosenStructs", Source, [.. Enumerable.Range(0, 28)])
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
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ChosenStructs;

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

        public sealed class Holder
        {
            public Pair Pair;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                int seed = input / 14;
                var first = new Pair(input, Text("a", seed));
                var second = new Pair(-input, Text("b", seed));
                string text = (input % 14) switch
                {
                    0 => Take(seed == 0 ? first : second, Number(seed)),
                    1 => Sliced("some text to cut".AsSpan(), seed),
                    2 => Decoded("one\\two\\three".AsSpan(), new char[32]),
                    3 => Nested(first, second, input + seed),
                    4 => Both(first, second, seed),
                    5 => Stored(new Holder(), first, second, seed),
                    6 => Returned(first, second, seed) + "|" + Returned(second, first, seed),
                    7 => Switched(first, second, seed * 2 + 1),
                    8 => InALoop(first, second),
                    9 => Collected(first, seed),
                    10 => Changed(first, second, seed),
                    11 => Amounts(1.5m, seed),
                    12 => Measured("12;345".AsSpan(), seed),
                    _ => Between(first, second, seed),
                };
                int hash = 17;
                foreach (char character in text) hash = hash * 31 + character;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Text(string text, int number) => text + number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Number(int number) => number * 7 + 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Take(Pair pair, int number) => pair + ":" + number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Take(Pair pair, Pair other, int number) => pair + ":" + other + ":" + number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Length(ReadOnlySpan<char> text, Span<char> into, int number)
            {
                text.CopyTo(into);
                return text.Length + number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Sliced(ReadOnlySpan<char> text, int seed)
            {
                Span<char> into = stackalloc char[32];
                int length = Length(seed == 0 ? text : text[(seed + 3)..], into[seed..], Number(seed));
                return new string(into[..20]).Replace('\0', '.') + length;
            }

            // Reads up to each backslash and past it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Decoded(ReadOnlySpan<char> text, Span<char> into)
            {
                int length = 0;
                while (true)
                {
                    int escape = text.IndexOf('\\');
                    ReadOnlySpan<char> plain = escape < 0 ? text : text[..escape];
                    length += Length(plain, into[length..], 0);
                    if (escape < 0) return new string(into[..length]);
                    text = text[(escape + 1)..];
                    into[length++] = '/';
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(Pair first, Pair second, int number) =>
                Take(number % 3 == 0 ? first : number % 3 == 1 ? second : new Pair(number, "new"), number > 5 ? Number(number) : 3);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Both(Pair first, Pair second, int seed) =>
                Take(seed == 0 ? first : second, seed == 0 ? second : first, Number(seed)) + Take(first, seed == 1 ? second : first, 2);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Stored(Holder holder, Pair first, Pair second, int seed)
            {
                holder.Pair = seed == 0 ? first : second;
                var pairs = new Pair[2];
                pairs[seed] = seed == 1 ? holder.Pair : new Pair(seed, "x");
                return holder.Pair + "|" + pairs[0] + "|" + pairs[1];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Returned(Pair first, Pair second, int seed) => seed == 0 ? first : second;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Switched(Pair first, Pair second, int number) => Take(first, number switch
            {
                0 => second,
                1 => first,
                2 => new Pair(2, "two"),
                3 => second,
                _ => default,
            }, Number(number));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop(Pair first, Pair second)
            {
                string text = "";
                for (int index = 0; index < 5; index++)
                {
                    text += Take(index % 2 == 0 ? first : second, index);
                    if (index == 2) first = second.First > 0 ? first : second;
                    second.First += index;
                }
                return text;
            }

            // The chosen struct alone holds the string while the other argument is made.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Collected(Pair first, int seed)
            {
                var young = new Pair(5, Text("young", seed));
                return Take(seed == 0 ? young : first, Collect(seed));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Collect(int seed)
            {
                object last = null;
                for (int index = 0; index < 300; index++) last = new object[] { last is null ? 1 : 2, Text("waste", index) };
                GC.Collect();
                return seed;
            }

            // What was chosen stays as it was when the local it came from changes before the call.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(Pair first, Pair second, int seed) =>
                Take(seed == 0 ? first : second, (first = second = new Pair(9, "later")).First) + first;

            // A later argument is computed from the struct that waits, with an address between them.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Measured(ReadOnlySpan<char> text, int seed)
            {
                ReadOnlySpan<char> number = text[..(text.IndexOf(';') + seed)];
                if (Parsed(number, out int value, 5, Number(number.Length)) && Parsed(text, out decimal amount, Number(seed), Number(value)))
                    return value + "|" + amount + "|" + number.ToString();
                return "none" + number.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Parsed(ReadOnlySpan<char> text, out int value, int added, int more)
            {
                value = text.Length + added * more;
                return text.Length > 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Parsed(ReadOnlySpan<char> text, out decimal value, int added, int more)
            {
                value = text.Length * 1.5m + added - more;
                return text[0] == '1';
            }

            // The struct's source changes, or the call for a later argument throws, while it waits.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Between(Pair first, Pair second, int seed)
            {
                string text = Take(first, Replace(ref first)) + first;
                try
                {
                    text += Take(second, 100 / seed);
                    text += Take(second, Number((int)(second = first).First));
                }
                catch (DivideByZeroException)
                {
                    text += "zero" + second;
                }
                return text + second;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Replace(ref Pair pair)
            {
                pair = new Pair(77, Text("replaced", Collect(3)));
                return 4;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Amounts(decimal amount, int seed) =>
                Sum(seed == 0 ? amount : -amount, seed == 0 ? null : 2.5m, Number(seed)) + "|" + Sum(amount, amount > 1 ? amount * 2 : default(decimal?), 0);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Sum(decimal amount, decimal? more, int number) => (amount + (more ?? 0) + number).ToString();
        }
        """;
}

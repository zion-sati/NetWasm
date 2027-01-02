// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Calls through an interface to classes of which several allocate and several don't, against desktop .NET, while only the caller
// holds what it made: once, twice in a row, in a loop, one call inside another, in a struct, under a handler that sees one throw,
// and dictionaries whose string comparers do the same.
public sealed class MixedDispatchRootsCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WhatTheCallerHoldsSurvivesEachReceiver(FinalWasmOptimization optimization) =>
        runner.Run(new("MixedDispatchRoots", "NetWasm.Correctness.MixedDispatchRoots", Source, [.. Enumerable.Range(0, 6 * 6)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.MixedDispatchRoots;

        public interface IStep
        {
            int[] Take(int[] given, int number);
        }

        // These allocate nothing.
        public sealed class Same : IStep
        {
            public int[] Take(int[] given, int number) => given;
        }

        public sealed class Kept(int[] own) : IStep
        {
            public int[] Take(int[] given, int number)
            {
                own[0] = given[0] + number;
                return own;
            }
        }

        // And these do.
        public sealed class Copy : IStep
        {
            public int[] Take(int[] given, int number) => [given[0] + number, given.Length];
        }

        public sealed class Grown : IStep
        {
            public int[] Take(int[] given, int number)
            {
                var grown = new int[given.Length + 3];
                for (var i = 0; i < given.Length; i++) grown[i] = given[i];
                var filler = new object[number % 5 + 1];
                filler[0] = grown;
                return (int[])filler[0];
            }
        }

        public sealed class Named : IStep
        {
            public int[] Take(int[] given, int number)
            {
                var name = number.ToString(CultureInfo.InvariantCulture) + "!";
                return [given[0], name.Length, name[0]];
            }
        }

        public sealed class Throwing : IStep
        {
            public int[] Take(int[] given, int number)
            {
                var twice = new int[] { given[0] * 2 };
                if (number % 3 == 0) throw new InvalidOperationException("at " + twice[0].ToString(CultureInfo.InvariantCulture));
                return twice;
            }
        }

        public sealed class ByLength : IEqualityComparer<string>
        {
            public bool Equals(string left, string right) => left.Length == right.Length;

            public int GetHashCode(string text) => text.Length;
        }

        public sealed class Trimmed : IEqualityComparer<string>
        {
            public bool Equals(string left, string right) => left.Trim() == right.Trim();

            public int GetHashCode(string text) => (text + " ").Trim().Length;
        }

        public struct Pair
        {
            public int[] First;
            public string Second;
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Text(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static string Text(int input)
            {
                IStep[] steps = [new Same(), new Kept(new int[2]), new Copy(), new Grown(), new Named(), new Throwing()];
                var first = steps[input % 6];
                var second = steps[input / 6];
                var text = "";
                for (var kind = 0; kind < 7; kind++)
                {
                    for (var number = 1; number < 5; number++) text += Outcome(kind, first, second, steps, number) + ";";
                }
                return text + Tables(input);
            }

            private static string Outcome(int kind, IStep first, IStep second, IStep[] steps, int number)
            {
                try
                {
                    return kind switch
                    {
                        0 => Once(first, number),
                        1 => Twice(first, second, number),
                        2 => Inside(first, second, number),
                        3 => InALoop(steps, first, number),
                        4 => InAStruct(first, second, number),
                        5 => Handled(first, number),
                        _ => OnOnePath(first, second, number),
                    };
                }
                catch (InvalidOperationException exception)
                {
                    return exception.Message;
                }
            }

            private static string Shown(int[] numbers)
            {
                var sum = 0;
                foreach (var number in numbers) sum = sum * 7 + number;
                return sum.ToString(CultureInfo.InvariantCulture);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Once(IStep step, int number)
            {
                int[] held = [number, number + 1];
                var name = "n" + number.ToString(CultureInfo.InvariantCulture);
                var taken = step.Take(held, number);
                return name + Shown(held) + "," + Shown(taken);
            }

            // What the first call stored for the collector, it stored on the way to some receivers only.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Twice(IStep first, IStep second, int number)
            {
                int[] held = [number, number + 2];
                int[] other = [number * 3];
                var one = first.Take(held, number);
                var two = second.Take(held, number + 1);
                var three = first.Take(other, number + 2);
                return Shown(held) + "," + Shown(other) + "," + Shown(one) + "," + Shown(two) + "," + Shown(three);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Inside(IStep first, IStep second, int number)
            {
                int[] held = [number, 5];
                return Shown(first.Take(second.Take([number, number], number), held[1])) + Shown(held);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop(IStep[] steps, IStep first, int number)
            {
                int[] held = [number, 1];
                var previous = first.Take(held, number);
                for (var i = 0; i < 12; i++)
                {
                    var step = steps[(i * number + number) % 5];
                    int[] made = [i, previous[0]];
                    previous = step.Take(made, i + 1);
                    held[1] += made[1] + previous.Length;
                }
                return Shown(held) + "," + Shown(previous);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InAStruct(IStep first, IStep second, int number)
            {
                var pair = new Pair { First = [number, 8], Second = "s" + number.ToString(CultureInfo.InvariantCulture) };
                var one = first.Take(pair.First, number);
                var two = second.Take(one, number);
                return pair.Second + Shown(pair.First) + "," + Shown(one) + "," + Shown(two);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Handled(IStep step, int number)
            {
                int[] held = [number, 9];
                try
                {
                    held[1] += step.Take(held, number).Length;
                }
                catch (InvalidOperationException exception)
                {
                    return exception.Message + Shown(held);
                }
                return Shown(held);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OnOnePath(IStep first, IStep second, int number)
            {
                int[] held = [number, 4];
                var taken = number % 2 == 0 ? first.Take(held, number) : held;
                return Shown(second.Take(taken, number)) + "," + Shown(held) + "," + Shown(taken);
            }

            private static string Tables(int input)
            {
                IEqualityComparer<string> comparer = (input % 6) switch
                {
                    0 => null,
                    1 => StringComparer.Ordinal,
                    2 => StringComparer.OrdinalIgnoreCase,
                    3 => new ByLength(),
                    4 => new Trimmed(),
                    _ => EqualityComparer<string>.Default,
                };
                return Table(new Dictionary<string, int[]>(comparer), input);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Table(Dictionary<string, int[]> table, int input)
            {
                for (var i = 0; i < 20; i++) table["Key " + ((i * 7 + input) % 13).ToString(CultureInfo.InvariantCulture)] = [i, input];
                var text = table.Count.ToString(CultureInfo.InvariantCulture);
                for (var i = 0; i < 20; i++)
                {
                    var key = (i % 2 == 0 ? "Key " : "KEY ") + i.ToString(CultureInfo.InvariantCulture) + (i % 3 == 0 ? " " : "");
                    int[] held = [i];
                    text += table.TryGetValue(key, out var found) ? key + Shown(found) + Shown(held) : "-" + Shown(held);
                }
                return text;
            }
        }
        """;
}

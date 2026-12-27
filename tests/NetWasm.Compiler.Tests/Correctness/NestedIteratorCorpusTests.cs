// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Iterators that enumerate other iterators, against desktop .NET: queries of several operators, iterator methods under an
// operator and under each other, and a method's own local that holds null or an object. Fusion takes the outer iterator
// apart first, then the one its enumerator field held, so when each source starts, ends and is disposed must stay, for a
// break, an exception from every place, a null source and a query run again. Every step is logged. The levels are named, as
// None and O0 fuse nothing.
public sealed class NestedIteratorCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void IteratorsOverIteratorsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("NestedIterators", "NetWasm.Correctness.NestedIterators", Source, [.. Enumerable.Range(0, 40)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.NestedIterators;

        public sealed class RefusedException(string message) : Exception(message);

        public sealed class Gate(string name, int width)
        {
            public string Name { get; } = name;
            public int Width = width;
            public int Closed;

            public int Close() => ++Closed * Width;
        }

        public static class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = "";
                var even = (input & 1) == 0;
                try
                {
                    Log((input >> 1) switch
                    {
                        0 => OddUnderWhere(Numbers(9), even ? 2 : 100).ToString(),
                        1 => OwnUnderOwn(Numbers(even ? 9 : 0)).ToString(),
                        2 => ThreeDeep(Numbers(9), even ? 9 : 4).ToString(),
                        3 => Chain(List(9), even ? 1 : 3).ToString(),
                        4 => LoggedChain(List(4), even ? -1 : 2).ToString(),
                        5 => Broken(Numbers(9), even ? 3 : 5).ToString(),
                        6 => LoggedOwn(Numbers(4), even ? 0 : 3, stop: -1).ToString(),
                        7 => LoggedOwn(Numbers(4), refused: -1, even ? 0 : 5).ToString(),
                        8 => Chain(even ? null : [], 1).ToString(),
                        9 => OwnUnderOwn(null).ToString(),
                        10 => InALoop(even ? 3 : 1),
                        11 => Twice(Numbers(5), even),
                        12 => ByHand(Numbers(even ? 5 : 1)),
                        13 => ConsumerThrows(Numbers(6), even ? 1 : 5).ToString(),
                        14 => MaybeHeld(even),
                        15 => HeldFromBefore(even ? 6 : 1),
                        16 => HeldOrThrown(even),
                        17 => MixedSources(Numbers(6), List(6), even).ToString(),
                        18 => LimitedChain(List(9), even ? 2 : 0).ToString(),
                        _ => InATry(Numbers(5), even ? 2 : -1),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + exception switch
                    {
                        RefusedException => exception.Message,
                        ArgumentNullException missing => "no " + missing.ParamName,
                        NullReferenceException => "nothing to read",
                        _ => "another",
                    });
                }
                var hash = 17;
                foreach (var character in s_log) hash = unchecked(hash * 31 + character);
                return hash;
            }

            private static void Log(string text) => s_log += text + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Numbers(int count)
            {
                var numbers = new int[count];
                for (var index = 0; index < count; index++) numbers[index] = index * 7 % 10;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> List(int count) => new(Numbers(count));

            private static IEnumerable<int> Odd(int[] numbers)
            {
                foreach (var number in numbers) if ((number & 1) != 0) yield return number;
            }

            private static IEnumerable<int> Doubled(IEnumerable<int> numbers)
            {
                foreach (var number in numbers) yield return number * 2;
            }

            private static IEnumerable<int> UpTo(IEnumerable<int> numbers, int limit)
            {
                foreach (var number in numbers)
                {
                    if (number > limit) yield break;
                    yield return number;
                }
            }

            private static IEnumerable<int> Logged(int[] numbers, string name, int refused)
            {
                Log(name + " starts");
                foreach (var number in numbers)
                {
                    if (number == refused) throw new RefusedException(name + " refused " + number);
                    Log(name + " gives " + number);
                    yield return number;
                }
                Log(name + " ends");
            }

            private static IEnumerable<int> Closing(IEnumerable<int> numbers)
            {
                try
                {
                    foreach (var number in numbers) yield return number + 1;
                }
                finally
                {
                    Log("closed");
                }
            }

            private static bool Keep(int number, int refused)
            {
                Log("keep " + number);
                return number == refused ? throw new RefusedException("no " + number) : number != 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OddUnderWhere(int[] numbers, int above)
            {
                long sum = 0;
                foreach (var number in Odd(numbers).Where(number => number > above)) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OwnUnderOwn(int[] numbers)
            {
                long sum = 0;
                foreach (var number in Doubled(Odd(numbers))) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ThreeDeep(int[] numbers, int limit)
            {
                long sum = 0;
                foreach (var number in Doubled(UpTo(Odd(numbers), limit))) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Chain(List<int> numbers, int above)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => number != 4).Select(static number => number + 1).Where(number => number > above))
                {
                    sum = sum * 10 + number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LoggedChain(List<int> numbers, int refused)
            {
                long sum = 0;
                foreach (var number in numbers.Where(number => Keep(number, refused)).Select(static number => { Log("map " + number); return number + 1; })
                    .Where(static number => { Log("last " + number); return number > 2; }))
                {
                    Log("got " + number);
                    sum = sum * 10 + number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Broken(int[] numbers, int last)
            {
                long sum = 0;
                foreach (var number in Closing(Logged(numbers, "source", refused: -1)))
                {
                    sum = sum * 10 + number;
                    if (number >= last) break;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LoggedOwn(int[] numbers, int refused, int stop)
            {
                long sum = 0;
                foreach (var number in Doubled(Logged(numbers, "source", refused)))
                {
                    if (number / 2 == stop) return -sum;
                    sum = sum * 10 + number;
                }
                return sum;
            }

            // Each time round makes both iterators again: what the last time left must not be read.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop(int rounds)
            {
                var text = "";
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var number in Doubled(Odd(Numbers(round * 3 + 1))))
                    {
                        if (number == 6 && round == 2) break;
                        text += number + ",";
                    }
                    text += "|";
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Twice(int[] numbers, bool broken)
            {
                var query = Doubled(Odd(numbers)).Where(static number => number > 2);
                var text = "";
                foreach (var number in query)
                {
                    text += number + ",";
                    if (broken) break;
                }
                foreach (var number in query) text += number + ".";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ByHand(int[] numbers)
            {
                var text = "";
                var each = Doubled(Odd(numbers)).GetEnumerator();
                while (each.MoveNext()) text += each.Current + ",";
                text += each.MoveNext() ? "more" : "done";
                each.Dispose();
                each.Dispose();
                return text + (each.MoveNext() ? "more" : "done");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ConsumerThrows(int[] numbers, int refused)
            {
                long sum = 0;
                foreach (var number in Closing(Odd(numbers).Where(static number => number > 0)))
                {
                    if (number - 1 == refused) throw new RefusedException("consumer after " + sum);
                    sum = sum * 10 + number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MaybeHeld(bool held)
            {
                var gate = new Gate("gate", 3);
                Gate open = null;
                var text = "";
                try
                {
                    if (held) open = gate;
                    text += open == null ? "shut" : open.Name;
                    open = null;
                    if (!held) open = gate;
                }
                finally
                {
                    if (open != null) text += open.Close();
                }
                return text + gate.Closed;
            }

            // The local still holds the object an earlier time round made.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string HeldFromBefore(int rounds)
            {
                Gate held = null;
                var text = "";
                for (var round = 0; round < rounds; round++)
                {
                    var gate = new Gate("gate", round);
                    if (held != null) text += held.Width + ",";
                    if (round % 3 == 0) held = gate;
                    else if (round % 3 == 2) held = null;
                }
                return text + (held == null ? "none" : held.Width.ToString());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string HeldOrThrown(bool held)
            {
                var gate = new Gate("gate", 5);
                Gate open = null;
                if (held) open = gate;
                return open.Name + open.Close();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long MixedSources(int[] numbers, List<int> list, bool first)
            {
                long sum = 0;
                foreach (var number in Doubled(first ? Odd(numbers) : list.Where(static number => number > 3))) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LimitedChain(List<int> numbers, int count)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => { Log("ask " + number); return (number & 1) == 0; }).Take(count)) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InATry(int[] numbers, int refused)
            {
                var text = "";
                try
                {
                    foreach (var number in Doubled(Logged(numbers, "inner", refused: 1)).Where(number => number / 2 != refused)) text += number + ",";
                }
                catch (RefusedException exception)
                {
                    text += "caught " + exception.Message;
                }
                finally
                {
                    Log("left");
                }
                return text;
            }
        }
        """;
}

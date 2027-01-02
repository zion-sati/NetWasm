// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Queries whose lambda is inlined into the library's loop, against desktop .NET. The loop then loads the lambda's object
// once and may read what it captured ahead of the loop, so each case is a way a captured value could change while the loop
// runs, or a way reading it early could throw where the query does not.
public sealed class CapturingQueryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void QueriesThatCaptureMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("CapturingQueries", "NetWasm.Correctness.CapturingQueries", Source, [.. Enumerable.Range(0, 17)])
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

        namespace NetWasm.Correctness.CapturingQueries;

        public sealed class Box
        {
            public int Value;
            public string Text;
            public Box Next;
        }

        public sealed class Window(int low)
        {
            private int _low = low;
            public int Calls;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public bool Slides(List<int> list, int by) => list.Any(value => { _low += by; Calls++; return value > _low + 3; });

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Above(int[] values) => values.Count(value => value > _low);
        }

        public static class EntryPoint
        {
            private static string log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                log = "";
                var list = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
                string text;
                try
                {
                    text = input switch
                    {
                        0 => Limits(list),
                        1 => Raised(list),
                        2 => ThroughAnother(list),
                        3 => NullText(list),
                        4 => NullText(new List<int>()),
                        5 => NullText(null),
                        6 => Throwing(list),
                        7 => ChangesTheList(list),
                        8 => Filled(list),
                        9 => FilledFromItself(list.ToArray()),
                        10 => Nested(list),
                        11 => InstanceFields(list),
                        12 => OtherSources(list),
                        13 => CalledBack(list),
                        14 => Own(list),
                        15 => Allocating(list),
                        _ => Chosen(list),
                    };
                }
                catch (Exception exception)
                {
                    // The harness gives a program no type names.
                    text = exception switch
                    {
                        NullReferenceException => "null reference",
                        ArgumentNullException => "null argument",
                        _ => "another exception",
                    };
                }
                text += "|" + log;
                var hash = 17;
                foreach (var c in text) hash = hash * 31 + c;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Above(List<int> list, int limit) => list.Any(value => value > limit);

            private static string Limits(List<int> list) =>
                $"{Above(list, 8)}{Above(list, 9)}{Above(list, -1)}{Above(new List<int>(), -1)}{list.All(value => value < list.Count + 1)}";

            // The lambda writes what it compares with.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Raised(List<int> list)
            {
                var limit = 0;
                var seen = 0;
                var found = list.Any(value => { seen++; limit += 2; return value > 14 - limit; });
                return $"{found},{seen},{limit}";
            }

            // The object the lambda reads is written through another variable that holds it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThroughAnother(List<int> list)
            {
                var box = new Box { Value = 100 };
                var alias = box;
                var count = list.Count(value => { alias.Value -= 20; return value > box.Value; });
                return $"{count},{box.Value}";
            }

            // Only an element makes the lambda look into the text, and a null list throws first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NullText(List<int> list)
            {
                var box = new Box();
                return $"{list.Any(value => value > box.Text.Length)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throwing(List<int> list)
            {
                var seen = 0;
                var zero = 4;
                try
                {
                    return $"{list.Any(value => { seen++; return 12 / (value - zero) > 100; })}";
                }
                catch (DivideByZeroException)
                {
                    return $"thrown {seen}";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangesTheList(List<int> list)
            {
                var index = 0;
                var found = list.Any(value => { if (index < 8) list[++index] = value + 2; return value > 12; });
                return $"{found},{index},{string.Join(",", list)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Filled(List<int> list)
            {
                var factor = 3;
                var running = 0;
                var scaled = list.Select(value => value * factor + 1).ToArray();
                var summed = list.Select(value => running += value * factor).ToArray();
                return $"{string.Join(",", scaled)};{string.Join(",", summed)};{running}";
            }

            // The lambda reads and writes the array the query goes over.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilledFromItself(int[] values)
            {
                var at = 0;
                var result = values.Select(value => { if (at < 8) values[++at] += value; return values[0] + value; }).ToArray();
                return $"{string.Join(",", result)};{string.Join(",", values)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(List<int> list)
            {
                var step = 1;
                return $"{list.Count(value => list.Any(other => other == value * 2 + step))},{list.Sum(value => list.Count(other => other < value))}";
            }

            private static string InstanceFields(List<int> list)
            {
                var window = new Window(0);
                var slides = window.Slides(list, 1);
                var stays = window.Slides(list, 0);
                return $"{slides},{stays},{window.Calls},{window.Above(list.ToArray())}";
            }

            private static IEnumerable<int> Logged(List<int> list)
            {
                try
                {
                    foreach (var value in list) yield return value;
                }
                finally
                {
                    log += "d";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool AboveIn(IEnumerable<int> source, int limit) => source.Any(value => value > limit);

            // The sources that are no list or array keep the loop with the finally.
            private static string OtherSources(List<int> list) =>
                $"{AboveIn(Logged(list), 3)}{AboveIn(Logged(list), 30)}{AboveIn(new HashSet<int>(list), 8)}{AboveIn(list.ToArray(), 8)}{AboveIn(list, 9)}";

            // The captured value changes in a method the lambda calls.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CalledBack(List<int> list)
            {
                var limit = 20;
                Action lower = () => limit -= 3;
                var found = list.Any(value => { lower(); return value > limit; });
                return $"{found},{limit}";
            }

            // A loop of the program's own that calls its delegate from two places, one behind a test.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(List<int> list, Func<int, int> first, Func<int, int> second)
            {
                var sum = 0;
                for (var index = 0; index < list.Count; index++)
                {
                    sum += first(list[index]);
                    if (sum > 20) sum -= second(first(index));
                }
                return sum + first(1);
            }

            private static string Own(List<int> list)
            {
                var factor = 5;
                var box = new Box { Value = 2, Next = new Box { Value = 3 } };
                return $"{Twice(list, value => value * factor, value => value + box.Next.Value++)},{box.Next.Value}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Allocating(List<int> list)
            {
                var prefix = new string('p', 3);
                var kept = new List<string>();
                var texts = list.Select(value => { kept.Add(prefix + value); return new string((char)('a' + value), value) + prefix; }).ToArray();
                return string.Concat(texts) + string.Concat(kept);
            }

            // The object of the lambda is one of two.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Chosen(List<int> list)
            {
                var text = "";
                for (var round = 0; round < 3; round++)
                {
                    var limit = round * 4;
                    Func<int, bool> test = round == 1 ? value => value > limit : value => value < limit;
                    text += $"{list.Count(test)},{list.Any(test)};";
                }
                return text;
            }
        }
        """;
}

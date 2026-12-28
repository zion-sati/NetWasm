// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Where and Select with an index, whose iterators keep their arguments in fields and give way to an empty array for an empty
// source, against desktop .NET: over arrays, lists and other sources, with lambdas that throw, count, change the source and make
// objects, queries read twice or left early, and a program's own method of the same form.
public sealed class IndexedQueryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void QueriesWithAnIndexMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("IndexedQueries", "NetWasm.Correctness.IndexedQueries", Source, [.. Enumerable.Range(0, 20)])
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

        namespace NetWasm.Correctness.IndexedQueries;

        public sealed class RefusedException(string message) : Exception(message);

        // Its fields hold each other, as well as what it is given.
        public sealed class Pair
        {
            public Pair Self;
            public int[] Values;
            public string Name;

            public int Sum(int by)
            {
                var sum = by;
                foreach (var x in Values) sum = sum * 3 + x;
                return ReferenceEquals(Self, this) ? sum : -sum;
            }
        }

        public static class EntryPoint
        {
            private static string log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                log = "";
                int[] array = [5, 12, 7, 130, 18, 2, 9];
                var list = new List<int>(array);
                string text;
                try
                {
                    text = input switch
                    {
                        0 => $"{Where(array)},{Where([])},{Where([4])},{Where([3, 5])}",
                        1 => $"{Select(array)},{Select([])},{Select([4])}",
                        2 => $"{Where(null)}",
                        3 => $"{Select(null)}",
                        4 => $"{WhereList(list, 3)},{WhereList([], 3)},{SelectList(list, 3)},{SelectList([], 3)}",
                        5 => $"{Refusing(array, 4)}",
                        6 => $"{Refusing(array, 9)}",
                        7 => $"{Changing(list)}",
                        8 => $"{ChangingArray(array)},{string.Join(",", array)}",
                        9 => ReadTwice(array, 2),
                        10 => $"{Early(array)}",
                        11 => Texts(["b", null, "ab", ""]),
                        12 => $"{Any(array)},{Any(list)},{Any(new HashSet<int>(list))},{Any(Logged(array))},{Any([])}",
                        13 => $"{Chained(array, 3)},{Chained([], 3)}",
                        14 => $"{Nested(array)}",
                        15 => $"{Own(array, 6)},{Own([], 6)}",
                        16 => $"{Own(null, 6)}",
                        17 => $"{Paired(array, true)},{Paired(array, false)}",
                        18 => $"{array.Where((Func<int, int, bool>)null).Count()}",
                        _ => $"{Where(Enumerable.Range(0, 300).ToArray())},{Select(Enumerable.Range(0, 300).ToArray())}",
                    };
                }
                catch (Exception exception)
                {
                    // The harness gives a program no type names.
                    text = exception switch
                    {
                        RefusedException => exception.Message,
                        InvalidOperationException => "changed",
                        ArgumentNullException => "null argument",
                        NullReferenceException => "null reference",
                        _ => "another exception",
                    };
                }

                var hash = 17;
                foreach (var c in text + "|" + log) hash = hash * 31 + c;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Where(int[] values)
            {
                var sum = 0;
                foreach (var x in values.Where(static (x, i) => ((x + i) & 1) != 0)) sum += x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Select(int[] values)
            {
                var sum = 0;
                foreach (var x in values.Select(static (x, i) => x * i)) sum += x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WhereList(List<int> values, int by) => values.Where((x, i) => x > i * by).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SelectList(List<int> values, int by)
            {
                var sum = 0;
                foreach (var x in values.Select((x, i) => x - i * by)) sum = sum * 3 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Refusing(int[] values, int at)
            {
                var sum = 0;
                try
                {
                    foreach (var x in values.Where((x, i) => i != at ? x > 5 : throw new RefusedException("at " + sum))) sum += x;
                }
                finally
                {
                    log += "sum" + sum;
                }

                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Changing(List<int> values)
            {
                var sum = 0;
                foreach (var x in values.Where((x, i) => { if (i == 3) values.Add(1); return x > 5; })) log += sum += x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ChangingArray(int[] values)
            {
                var sum = 0;
                foreach (var x in values.Select((x, i) => { if (i + 1 < values.Length) values[i + 1] += x; return x + i; })) sum = sum * 3 + x;
                return sum;
            }

            // The query is an object of its own here.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadTwice(int[] values, int from)
            {
                var query = values.Where((x, i) => i >= from);
                var first = query.Sum();
                from = 4;
                values[5] = 40;
                return $"{first},{query.Sum()},{query.Count()}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Early(int[] values)
            {
                var sum = 0;
                foreach (var x in values.Select((x, i) => { log += i; return x * i; }))
                {
                    if (x > 100) break;
                    sum += x;
                }

                return sum;
            }

            // The lambdas make objects, so what the loop holds must live.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Texts(string[] values)
            {
                var prefix = new string('p', 2);
                var text = "";
                foreach (var x in values.Select((x, i) => prefix + x + new string('q', i))) text += x + prefix;
                return text;
            }

            private static IEnumerable<int> Logged(int[] values)
            {
                try
                {
                    foreach (var x in values)
                    {
                        log += "y" + x;
                        yield return x;
                    }
                }
                finally
                {
                    log += "d";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Any(IEnumerable<int> values)
            {
                var sum = 0;
                foreach (var x in values.Where(static (x, i) => ((x ^ i) & 1) == 0)) sum = sum * 3 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Chained(int[] values, int by)
            {
                var sum = 0;
                foreach (var x in values.Select((x, i) => x + i * by).Where((x, i) => x > i).Select((x, i) => x - i)) sum = sum * 3 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int[] values)
            {
                var sum = 0;
                foreach (var x in values.Where(static (x, i) => i < 4))
                {
                    foreach (var y in values.Where((y, j) => y > x + j)) sum = sum * 3 + y;
                }

                return sum;
            }

            // A method of the program's own that gives an empty array or its iterator.
            private static IEnumerable<int> Above(int[] values, int low)
            {
                ArgumentNullException.ThrowIfNull(values);
                return values.Length == 0 ? [] : Walk(values, low);
            }

            private static IEnumerable<int> Walk(int[] values, int low)
            {
                var index = -1;
                foreach (var x in values)
                {
                    checked { index++; }
                    if (x > low + index) yield return x;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Own(int[] values, int low)
            {
                var sum = 0;
                foreach (var x in Above(values, low)) sum = sum * 3 + x;
                return sum;
            }

            private static readonly Pair Shared = new() { Values = [1], Name = "shared" };

            private static Pair Make(int[] values, string name)
            {
                var pair = new Pair { Values = values, Name = name };
                pair.Self = pair;
                return pair;
            }

            // The object that meets the shared one holds itself.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Paired(int[] values, bool own)
            {
                var pair = own ? Make(values, "own") : Shared;
                return pair.Sum(pair.Name.Length);
            }
        }
        """;
}

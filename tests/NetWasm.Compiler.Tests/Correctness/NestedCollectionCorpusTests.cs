// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over a collection of collections, by SelectMany and by iterators of the program's own. Their finally disposes the inner
// enumerator and the outer one, whichever there is: the log tells when each is disposed, also where a loop ends early or throws.
public sealed class NestedCollectionCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsOverCollectionsOfCollectionsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("NestedCollections", "NetWasm.Correctness.NestedCollections", Source, [.. Enumerable.Range(0, 48)])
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
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.NestedCollections;

        public sealed class RefusedException(string message) : Exception(message);

        // Says when its enumerator is made and disposed.
        public sealed class Told(string name, int count) : IEnumerable<int>
        {
            public IEnumerator<int> GetEnumerator()
            {
                EntryPoint.Log("open " + name);
                try
                {
                    for (var index = 0; index < count; index++) yield return index;
                }
                finally
                {
                    EntryPoint.Log("close " + name);
                }
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public static class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = "";
                var variant = input & 3;
                try
                {
                    Log((input >> 2) switch
                    {
                        0 => Many(Lists(variant)).ToString(),
                        1 => ManyWithResults(Lists(variant)).ToString(),
                        2 => Early(Lists(3), variant * 2).ToString(),
                        3 => Flat(Lists(variant)).ToString(),
                        4 => FlatEarly(Lists(3), variant * 2).ToString(),
                        5 => Refusing(Lists(3), variant * 3).ToString(),
                        6 => Changed(Lists(3), variant),
                        7 => Logged(variant),
                        8 => WithNull(variant).ToString(),
                        9 => Kinds(variant).ToString(),
                        10 => Twice(Lists(variant)).ToString(),
                        _ => ThreeDeep(variant).ToString(),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + exception switch
                    {
                        RefusedException => exception.Message,
                        ArgumentNullException missing => "no " + missing.ParamName,
                        NullReferenceException => "nothing to read",
                        InvalidOperationException => "changed",
                        _ => "another",
                    });
                }
                var hash = 17;
                foreach (var character in s_log) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static void Log(string text) => s_log += text + ";";

            // Lists of 0, 1, 2 ... numbers, the empty one first, in the middle or last.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<List<int>> Lists(int count)
            {
                var lists = new List<List<int>>();
                for (var outer = 0; outer < count * 2; outer++)
                {
                    var list = new List<int>();
                    for (var inner = 0; inner < (outer * 3 + count) % 4; inner++) list.Add(outer * 10 + inner);
                    lists.Add(list);
                }
                return lists;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Many(List<List<int>> lists)
            {
                long sum = 1;
                foreach (var number in lists.SelectMany(static list => list)) sum = sum * 7 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ManyWithResults(List<List<int>> lists)
            {
                long sum = 1;
                foreach (var number in lists.SelectMany(static list => list, static (list, number) => list.Count * 100 + number)) sum = sum * 7 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Early(List<List<int>> lists, int last)
            {
                long sum = 1;
                foreach (var number in lists.SelectMany(static list => list))
                {
                    if (last-- == 0) break;
                    sum = sum * 7 + number;
                }
                return sum;
            }

            private static IEnumerable<int> Flattened(IEnumerable<IEnumerable<int>> collections)
            {
                foreach (var collection in collections)
                {
                    foreach (var number in collection) yield return number;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Flat(List<List<int>> lists)
            {
                long sum = 1;
                foreach (var number in Flattened(lists)) sum = sum * 7 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long FlatEarly(List<List<int>> lists, int last)
            {
                long sum = 1;
                foreach (var number in Flattened(lists))
                {
                    if (last-- == 0) return -sum;
                    sum = sum * 7 + number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Checked(int number, int refused) => number == refused ? throw new RefusedException("refused " + number) : number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Refusing(List<List<int>> lists, int at)
            {
                long sum = 1;
                var seen = 0;
                try
                {
                    foreach (var number in lists.SelectMany(static list => list)) sum = sum * 7 + Checked(seen++, at);
                }
                finally
                {
                    Log("seen " + seen + " " + sum);
                }
                return sum;
            }

            // The inner list, the outer one or neither changes while the loop runs.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(List<List<int>> lists, int variant)
            {
                var seen = 0;
                foreach (var number in lists.SelectMany(static list => list))
                {
                    seen++;
                    if (seen == 2 && variant == 1) lists[^1].Add(number);
                    if (seen == 2 && variant == 2) lists.Add([number]);
                    if (seen == 2 && variant == 3) foreach (var list in lists) list.Add(1);
                    Log(number.ToString());
                }
                return "saw " + seen;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Logged(int variant)
            {
                IEnumerable<IEnumerable<int>> collections = [new Told("a", 2), new Told("b", 0), new Told("c", 3)];
                var seen = 0;
                foreach (var number in variant == 3 ? Flattened(collections) : collections.SelectMany(static collection => collection))
                {
                    Log(number.ToString());
                    if (++seen == variant * 2 && variant != 3) break;
                }
                return "saw " + seen;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long WithNull(int variant)
            {
                List<List<int>> lists = variant switch { 0 => null, 1 => [null], 2 => [[1, 2], null, [3]], _ => [[], [4]] };
                long sum = 1;
                foreach (var number in lists.SelectMany(static list => list))
                {
                    Log(number.ToString());
                    sum = sum * 7 + number;
                }
                return sum;
            }

            // Arrays, lists and sets, one inside another.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Kinds(int variant)
            {
                long sum = 1;
                if (variant == 0) foreach (var number in new int[][] { [1, 2], [], [3] }.SelectMany(static numbers => numbers)) sum = sum * 7 + number;
                if (variant == 1) foreach (var number in new List<int[]> { new[] { 4 }, new int[0], new[] { 5, 6 } }.SelectMany(static numbers => numbers)) sum = sum * 7 + number;
                if (variant == 2) foreach (var number in Flattened(new List<int>[] { [7], [], [8, 9] })) sum = sum * 7 + number;
                if (variant == 3) foreach (var letter in new List<string> { "ab", "", "c" }.SelectMany(static text => text)) sum = sum * 7 + letter;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Twice(List<List<int>> lists)
            {
                IEnumerable<List<int>> first = lists;
                long sum = 1;
                foreach (var list in first) sum = sum * 7 + list.Count;
                IEnumerable<List<int>> second = lists;
                foreach (var list in second) foreach (var number in list) sum ^= number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ThreeDeep(int variant)
            {
                List<List<List<int>>> all = [Lists(variant), [], Lists(1)];
                long sum = 1;
                foreach (var number in all.SelectMany(static lists => lists).SelectMany(static list => list).Where(static number => (number & 1) == 0)) sum = sum * 7 + number;
                return sum;
            }
        }
        """;
}

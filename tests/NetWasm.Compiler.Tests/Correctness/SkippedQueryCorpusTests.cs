// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Queries with Skip and Take over a List, an array, a HashSet and a source that logs its steps, against desktop .NET: their
// iterators are made by a method the operator calls, and go once both are in the caller. So a count of zero, a negative one
// and one past the end, a source changed during the loop, a query read twice, a lambda that throws, an early end and a null
// source must do what they did. One method makes more such calls than the compiler tries, after a query that needs its try;
// another returns its own result or another method's. The levels are named, as None and O0 replace nothing.
public sealed class SkippedQueryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void SkippedQueriesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("SkippedQueries", "NetWasm.Correctness.SkippedQueries", Source, [.. Enumerable.Range(0, 58)])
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

        namespace NetWasm.Correctness.SkippedQueries;

        public sealed class RefusedException(string message) : Exception(message);

        // Says when it is read, moved and disposed.
        public sealed class Steps(int count, int refused = -1) : IEnumerable<int>, IEnumerator<int>
        {
            public int Current { get; private set; }

            object IEnumerator.Current => Current;

            public IEnumerator<int> GetEnumerator()
            {
                EntryPoint.Log("read");
                Current = 0;
                return this;
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            public bool MoveNext()
            {
                if (Current + 1 == refused) throw new RefusedException("refused " + refused);
                EntryPoint.Log("moved");
                return Current++ < count;
            }

            public void Dispose() => EntryPoint.Log("disposed");

            public void Reset() => throw new NotSupportedException();
        }

        // A list as a program's own, which says what is asked of it.
        public sealed class Shelf(int count) : IList<int>
        {
            public int Count
            {
                get
                {
                    EntryPoint.Log("count");
                    return count;
                }
            }

            public bool IsReadOnly => true;

            public int this[int index]
            {
                get
                {
                    EntryPoint.Log("item " + index);
                    return index < count ? index * 3 : throw new ArgumentOutOfRangeException(nameof(index));
                }
                set => throw new NotSupportedException();
            }

            public IEnumerator<int> GetEnumerator() => throw new RefusedException("not by an enumerator");

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            public bool Contains(int item) => false;

            public int IndexOf(int item) => -1;

            public void CopyTo(int[] array, int index) => throw new NotSupportedException();

            public void Add(int item) => throw new NotSupportedException();

            public void Insert(int index, int item) => throw new NotSupportedException();

            public bool Remove(int item) => throw new NotSupportedException();

            public void RemoveAt(int index) => throw new NotSupportedException();

            public void Clear() => throw new NotSupportedException();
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
                        0 => Rest(List(12), even ? 10 : 11),
                        1 => Rest(List(12), even ? 12 : 20),
                        2 => Rest(List(4), even ? 0 : -3),
                        3 => Rest(even ? List(0) : null, 1),
                        4 => Rest(List(1), even ? 1 : int.MaxValue),
                        5 => First(List(12), even ? 5 : 20),
                        6 => First(List(12), even ? 0 : -1),
                        7 => First(even ? List(0) : null, 3),
                        8 => RestOfArray(even ? [1, 2, 3, 4, 5] : []),
                        9 => RestOfArray(even ? [1] : null),
                        10 => RestOfNames(even ? ["a", "b", "c", null, "e"] : new object[] { "x", 3, "y" }),
                        11 => RestOfSet(even ? 7 : 1),
                        12 => RestOfSteps(new Steps(even ? 5 : 1)),
                        13 => RestOfSteps(new Steps(5, refused: even ? 2 : 4)),
                        14 => FirstOfSteps(new Steps(even ? 5 : 1)),
                        15 => RestOfShelf(new Shelf(even ? 5 : 1)),
                        16 => Filtered(List(9), even ? 3 : 9),
                        17 => FilterThatThrows(List(9), even ? 5 : 50),
                        18 => Shrinking(List(9), even ? 6 : 50),
                        19 => Growing(List(5), even ? 2 : 50),
                        20 => ReadTwice(List(6), added: even),
                        21 => ReadInItself(List(even ? 5 : 2)),
                        22 => EndedEarly(new Steps(6), even ? 3 : 50),
                        23 => Middle(List(12), even ? 4 : 1),
                        24 => ManyParts(List(12), even),
                        25 => EitherQuery(List(6), even),
                        26 => EitherSource(even),
                        27 => Selected(List(even ? 8 : 0)),
                        _ => Counted(List(even ? 8 : 1)),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + exception switch
                    {
                        RefusedException => exception.Message,
                        ArgumentOutOfRangeException => "past the end",
                        ArgumentNullException => "nothing to use",
                        InvalidOperationException => "changed or empty",
                        InvalidCastException => "another type",
                        NullReferenceException => "nothing to read",
                        _ => "another",
                    });
                }
                var hash = 17;
                foreach (var character in s_log) hash = unchecked(hash * 31 + character);
                return hash;
            }

            internal static void Log(string text) => s_log += text + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> List(int count)
            {
                var list = new List<int>();
                for (var item = 1; item <= count; item++) list.Add(item);
                return list;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Rest(List<int> list, int count)
            {
                var text = "";
                foreach (var item in list.Skip(count)) text += item + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string First(List<int> list, int count)
            {
                var text = "";
                foreach (var item in list.Take(count)) text += item + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RestOfArray(int[] items)
            {
                var sum = 0;
                foreach (var item in items.Skip(2)) sum = sum * 10 + item;
                foreach (var item in items.Take(2)) sum = sum * 10 + item;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RestOfNames(object[] items)
            {
                var text = "";
                foreach (var item in items.Skip(1)) text += ((string)item ?? "none") + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RestOfSet(int count)
            {
                var set = new HashSet<int>(List(count));
                var text = "";
                foreach (var item in set.Skip(2)) text += item + ",";
                foreach (var item in set.Take(2)) text += item + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RestOfSteps(Steps steps)
            {
                foreach (var item in steps.Skip(2)) Log("item " + item);
                return "done";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FirstOfSteps(Steps steps)
            {
                foreach (var item in steps.Take(2)) Log("item " + item);
                return "done";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RestOfShelf(Shelf shelf)
            {
                foreach (var item in shelf.Skip(2)) Log("got " + item);
                foreach (var item in shelf.Take(2)) Log("got " + item);
                return "done";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Filtered(List<int> list, int count)
            {
                var sum = 0;
                foreach (var item in list.Skip(count).Where(static item => item % 2 == 0)) sum = sum * 10 + item;
                foreach (var item in list.Where(static item => item % 2 == 0).Skip(1)) sum = sum * 10 + item;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilterThatThrows(List<int> list, int refused)
            {
                var sum = 0;
                try
                {
                    foreach (var item in list.Skip(2).Where(item => item == refused ? throw new RefusedException("item " + item) : item > 3)) sum += item;
                }
                finally
                {
                    Log("sum " + sum);
                }
                return "done";
            }

            // Skip reads a List by its index, so a change is no error.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Shrinking(List<int> list, int last)
            {
                var text = "";
                foreach (var item in list.Skip(2))
                {
                    text += item + ",";
                    if (item == last) list.RemoveRange(4, list.Count - 4);
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Growing(List<int> list, int more)
            {
                var text = "";
                foreach (var item in list.Take(8))
                {
                    text += item + ",";
                    if (item == more) list.AddRange([20, 21, 22, 23, 24]);
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadTwice(List<int> list, bool added)
            {
                var query = list.Skip(2);
                var text = "";
                foreach (var item in query) text += item + ",";
                if (added) list.Add(30);
                foreach (var item in query) text += item + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadInItself(List<int> list)
            {
                var query = list.Skip(1);
                var text = "";
                foreach (var outer in query)
                {
                    foreach (var inner in query) text += outer * inner + ",";
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string EndedEarly(Steps steps, int last)
            {
                foreach (var item in steps.Skip(1))
                {
                    if (item == last) return "ended at " + item;
                }
                return "read all";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Middle(List<int> list, int count)
            {
                var text = "";
                foreach (var item in list.Skip(count).Take(3)) text += item + ",";
                foreach (var item in list.Take(6).Skip(count)) text += item + ",";
                return text;
            }

            // The first query needs one of the tries, of which there are fewer than calls.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ManyParts(List<int> list, bool all)
            {
                var sum = 0;
                foreach (var item in list.Where(static item => item > 2)) sum += item;
                foreach (var item in list.Skip(1)) sum += item;
                foreach (var item in list.Skip(2)) sum += item * 2;
                foreach (var item in list.Skip(3)) sum += item * 3;
                foreach (var item in list.Skip(4)) sum += item * 4;
                foreach (var item in list.Skip(5)) sum += item * 5;
                if (!all) return sum.ToString();
                foreach (var item in list.Take(1)) sum += item * 6;
                foreach (var item in list.Take(2)) sum += item * 7;
                foreach (var item in list.Take(3)) sum += item * 8;
                foreach (var item in list.Take(4)) sum += item * 9;
                foreach (var item in list.Take(5)) sum += item * 10;
                return sum.ToString();
            }

            // A program's own operators: one that passes on another's result, and one that does or makes its own.
            private static IEnumerable<int> Late(List<int> list) => list.Skip(3);

            private static IEnumerable<int> LateOrOdd(List<int> list, bool late)
            {
                IEnumerable<int> query;
                if (late) query = Late(list);
                else query = list.Where(static item => item % 2 == 1);
                return query;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string EitherQuery(List<int> list, bool late)
            {
                var text = "";
                foreach (var item in Late(list)) text += item + ",";
                foreach (var item in LateOrOdd(list, late)) text += item + ",";
                foreach (var item in LateOrOdd(list, late: false)) text += item + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string EitherSource(bool listed)
            {
                IEnumerable<int> source = listed ? List(5) : new Steps(5);
                var sum = 0;
                foreach (var item in source.Skip(2)) sum = sum * 10 + item;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Selected(List<int> list)
            {
                var text = "";
                foreach (var item in list.Skip(3).Select(static item => item * item)) text += item + ",";
                foreach (var item in list.Select(static item => item * item).Skip(3)) text += item + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Counted(List<int> list) =>
                list.Skip(3).Count() + " " + list.Skip(3).Any() + " " + list.Skip(3).FirstOrDefault() + " " + list.Take(3).Last() + " " +
                list.Skip(1).Sum() + " " + string.Join(',', list.Skip(2).ToArray()) + " " + list.Take(4).ToList().Count;
        }
        """;
}

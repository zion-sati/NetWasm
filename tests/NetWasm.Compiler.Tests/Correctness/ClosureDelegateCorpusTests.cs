// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Lambdas that C# makes once for each closure and keeps in a field of it, against desktop .NET: those in a loop that capture
// a variable declared outside the loop. The compiler makes such a delegate anew where it is read again, or leaves it out, so
// each case is a way the kept one could be seen: a captured value changed between two runs of the query or in the loop's
// body, a delegate that is stored, passed on or compared, a closure that is replaced, and bodies that throw or are left early,
// in ordinary, async and iterator methods.
public sealed class ClosureDelegateCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LambdasKeptInTheirClosureMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ClosureDelegates", "NetWasm.Correctness.ClosureDelegates", Source, [.. Enumerable.Range(0, 28)])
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
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.ClosureDelegates;

        public sealed class RefusedException(string message) : Exception(message);

        public static class EntryPoint
        {
            private static string log = "";
            private static readonly List<Func<int, bool>> kept = [];
            private static TaskCompletionSource pending;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                log = "";
                kept.Clear();
                List<int> list = [5, 12, 7, 30, 18, 2, 9, 24, 11, 6];
                string text;
                try
                {
                    text = input switch
                    {
                        0 => Header(list, 8),
                        1 => Header([], 8),
                        2 => Header([9], 8),
                        3 => HeaderInLoop(list, 3),
                        4 => ChangedInBody(list, 4),
                        5 => ChangedBetween(list, 4),
                        6 => TwiceInOne(list, 6),
                        7 => TwoLambdas(list, 6),
                        8 => Stored(list, 6),
                        9 => PassedOn(list, 6),
                        10 => Same(3),
                        11 => BodyThrows(list, 6, 24),
                        12 => LambdaThrows(list, 6),
                        13 => LeftEarly(list, 6),
                        14 => ListChanged(list, 6),
                        15 => ClosureEachRound(list, 4),
                        16 => Nested(list, 3),
                        17 => string.Join(",", Yielded(list, 3)),
                        18 => string.Join(",", Yielded(list, 3).Take(4)),
                        19 => Resumed(Awaited(list, 3)),
                        20 => Generic(list, 9, 3),
                        21 => Generic(["b", "a", "d", "c"], "b", 2),
                        22 => new Window(7).Slides(list, 3),
                        23 => Arrays([5, 12, 7, 30, 18, 2], 3),
                        24 => MadeByCondition(list, 4),
                        25 => InAFinally(list, 3),
                        26 => Collected(list, 3),
                        _ => Unused(list, 3),
                    };
                }
                catch (Exception exception)
                {
                    text = exception.GetType().Name;
                }
                var hash = 17;
                foreach (var character in log + text) hash = unchecked(hash * 31 + character);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Header(List<int> list, int limit)
            {
                var sum = 0;
                foreach (var item in list.Where(item => item > limit)) sum = sum * 3 + item;
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string HeaderInLoop(List<int> list, int rounds)
            {
                var (sum, limit) = (0, 6);
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in list.Where(item => item > limit)) sum = sum * 3 + item;
                }
                return $"{sum}";
            }

            // The closure is shared: the loop's body moves the limit the query is comparing with.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedInBody(List<int> list, int rounds)
            {
                var (sum, limit) = (0, 2);
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in list.Where(item => item > limit)) { sum = sum * 3 + item; limit++; }
                    limit -= 4;
                }
                return $"{sum},{limit}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedBetween(List<int> list, int rounds)
            {
                var (text, limit) = ("", 0);
                for (var round = 0; round < rounds; round++)
                {
                    var query = list.Where(item => item > limit);
                    limit = round * 5;
                    text += query.Sum() + ",";
                    limit += 7;
                    text += query.Count() + ";";
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwiceInOne(List<int> list, int limit)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    foreach (var item in list.Where(item => item > limit)) sum += item;
                    limit += 2;
                    foreach (var item in list.Where(item => item > limit)) sum = sum * 2 - item;
                }
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoLambdas(List<int> list, int limit)
            {
                var sum = 0;
                for (var round = 1; round < 4; round++)
                {
                    foreach (var item in list.Where(item => item > limit).Select(item => item * limit)) sum = sum * 3 + item;
                    limit--;
                }
                return $"{sum}";
            }

            // The delegates outlive the loop, and each is the closure's only one.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Stored(List<int> list, int limit)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    Func<int, bool> above = item => item > limit;
                    kept.Add(above);
                    foreach (var item in list.Where(above)) sum += item;
                    limit += 3;
                }
                return $"{sum},{Kept(12)},{ReferenceEquals(kept[0], kept[2])},{ReferenceEquals(kept[0].Target, kept[1].Target)}";
            }

            private static string Kept(int value) => string.Join("", kept.Select(above => above(value) ? "y" : "n"));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedOn(List<int> list, int limit)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    sum += Counted(list, item => item > limit);
                    limit += 4;
                }
                return $"{sum},{Kept(12)},{ReferenceEquals(kept[0], kept[1])}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted(List<int> list, Func<int, bool> above)
            {
                kept.Add(above);
                return list.Count(above);
            }

            // One lambda evaluated twice gives one object in a loop with one closure.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Same(int rounds)
            {
                var (value, text) = (0, "");
                Func<int> last = null;
                for (var round = 0; round < rounds; round++)
                {
                    Func<int> next = () => ++value;
                    text += $"{ReferenceEquals(last, next)},{next()},{last?.Invoke()};";
                    last = next;
                }
                return text + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BodyThrows(List<int> list, int limit, int refused)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    try
                    {
                        foreach (var item in list.Where(item => item > limit))
                        {
                            if (item == refused) throw new RefusedException($"{item}");
                            sum = sum * 3 + item;
                        }
                    }
                    catch (RefusedException exception) { log += exception.Message; limit += 9; }
                }
                return $"{sum},{limit}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LambdaThrows(List<int> list, int limit)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    try
                    {
                        foreach (var item in list.Where(item => item == limit * 2 ? throw new RefusedException($"{item}") : item > limit)) sum = sum * 3 + item;
                    }
                    catch (RefusedException exception) { log += exception.Message; limit++; }
                }
                return $"{sum},{limit}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LeftEarly(List<int> list, int limit)
            {
                var sum = 0;
                for (var round = 0; round < 4; round++)
                {
                    foreach (var item in list.Where(item => { log += item + " "; return item > limit; }))
                    {
                        if (item > 20) break;
                        if (item == 12 && round == 2) return $"returned {sum}";
                        sum += item;
                    }
                    limit++;
                }
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ListChanged(List<int> list, int limit)
            {
                var sum = 0;
                for (var round = 0; round < 2; round++)
                {
                    try
                    {
                        foreach (var item in list.Where(item => item > limit)) { sum += item; if (item == 18) list.Add(limit); }
                    }
                    catch (InvalidOperationException) { log += "changed "; list.Remove(18); }
                }
                return $"{sum},{list.Count}";
            }

            // Each round has a closure of its own, and the delegate of the round before still has its own value.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ClosureEachRound(List<int> list, int rounds)
            {
                var sum = 0;
                Func<int, bool> last = null;
                for (var round = 0; round < rounds; round++)
                {
                    var limit = round * 6;
                    for (var again = 0; again < 2; again++)
                    {
                        Func<int, bool> above = item => item > limit;
                        foreach (var item in list.Where(above)) sum = sum * 3 + item;
                        if (last != null) sum += list.Count(last);
                        if (again == 1) last = above;
                        limit++;
                    }
                }
                return $"{sum}";
            }

            // The inner closure reaches the outer one through a field.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(List<int> list, int rounds)
            {
                var (sum, low) = (0, 5);
                for (var round = 0; round < rounds; round++)
                {
                    var high = 30 - round * 4;
                    for (var again = 0; again < 2; again++)
                    {
                        foreach (var item in list.Where(item => item > low && item < high)) sum = sum * 3 + item;
                        foreach (var item in list.Where(item => item > low)) sum -= item;
                        high--;
                        low++;
                    }
                }
                return $"{sum}";
            }

            private static IEnumerable<int> Yielded(List<int> list, int rounds)
            {
                var limit = 4;
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in list.Where(item => item > limit)) { limit++; yield return item * 100 + limit; }
                    limit -= 6;
                }
            }

            // The method waits at every third item, and goes on from here.
            private static string Resumed(Task<string> task)
            {
                var times = 0;
                for (; !task.IsCompleted; times++) pending.SetResult();
                return $"{task.Result} after {times}";
            }

            private static async Task<string> Awaited(List<int> list, int rounds)
            {
                var (sum, limit) = (0, 4);
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in list.Where(item => item > limit))
                    {
                        if (item % 3 == 0) await (pending = new()).Task;
                        sum = sum * 3 + item;
                        limit++;
                    }
                    limit -= 5;
                    sum += list.Count(item => item > limit);
                }
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Generic<T>(List<T> list, T limit, int rounds) where T : IComparable<T>
            {
                var text = "";
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in list.Where(item => item.CompareTo(limit) > 0)) text += item + ",";
                    limit = list[round];
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Arrays(int[] values, int rounds)
            {
                var (sum, limit) = (0, 4);
                for (var round = 0; round < rounds; round++)
                {
                    sum = sum * 3 + values.Where(value => value > limit).Sum() + values.Count(value => value < limit);
                    limit += 5;
                }
                return $"{sum}";
            }

            // The closure is one of two.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeByCondition(List<int> list, int rounds)
            {
                var (sum, low, high) = (0, 5, 20);
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in list.Where(round % 2 == 0 ? item => item > low : item => item < high)) sum = sum * 3 + item;
                    low += 2;
                    high -= 3;
                }
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InAFinally(List<int> list, int rounds)
            {
                var (sum, limit) = (0, 8);
                for (var round = 0; round < rounds; round++)
                {
                    try { limit += 100 / (round - 1); }
                    catch (DivideByZeroException) { foreach (var item in list.Where(item => item > limit)) sum = sum * 2 + item; }
                    finally { foreach (var item in list.Where(item => item > limit)) sum = sum * 3 + item; }
                }
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Collected(List<int> list, int rounds)
            {
                var (sum, words) = (0, new List<string>());
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in list.Where(item => { GC.Collect(); return item > words.Count * 2; })) { sum = sum * 3 + item; words.Add(new string('x', item)); }
                }
                return $"{sum},{words.Sum(word => word.Length)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Unused(List<int> list, int rounds)
            {
                var limit = 0;
                for (var round = 0; round < rounds; round++)
                {
                    Func<int, bool> above = item => item > limit;
                    _ = above;
                    limit += list.Count;
                }
                return $"{limit}";
            }

            private sealed class Window(int low)
            {
                private int _low = low;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public string Slides(List<int> list, int rounds)
                {
                    var (sum, high) = (0, 25);
                    for (var round = 0; round < rounds; round++)
                    {
                        foreach (var item in list.Where(item => item > _low && item < high)) { sum = sum * 3 + item; _low++; }
                        foreach (var item in list.Where(item => item < _low)) sum++;
                        high -= 2;
                        _low -= 3;
                    }
                    return $"{sum},{_low}";
                }
            }
        }
        """;
}

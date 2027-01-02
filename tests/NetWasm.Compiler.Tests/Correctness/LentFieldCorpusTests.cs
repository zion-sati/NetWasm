// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Objects that lend a field's address to a call, against desktop .NET: iterator methods that loop over a List or another
// collection with a struct enumerator, hold a lock, or keep what TryGetValue gave them, and plain objects whose methods
// pass a field by reference. The object goes and its fields become locals, so what a callee writes through the address,
// also before it throws, and what two addresses of one field see, must stay. So must what a finally clears, where
// something reads it later. Every step is logged. The levels are named,
// as None and O0 replace nothing.
public sealed class LentFieldCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ObjectsThatLendAFieldMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("LentFields", "NetWasm.Correctness.LentFields", Source, [.. Enumerable.Range(0, 74)])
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
        using System.Runtime.InteropServices;
        using System.Threading;

        namespace NetWasm.Correctness.LentFields;

        public sealed class RefusedException(string message) : Exception(message);

        public struct Named(string name, int size)
        {
            public string Name = name;
            public int Size = size;
        }

        // A class whose methods lend its fields.
        public sealed class Tally(int start)
        {
            private int _count = start;
            private int _limit = 100;
            private Named _named = new("first", 1);

            public int Count => _count;

            public int Limit => _limit;

            public string Name => _named.Name + _named.Size;

            public void Add(int more) => EntryPoint.AddTo(ref _count, more);

            public void AddThenThrow(int more) => EntryPoint.AddThenThrow(ref _count, more);

            public void Swap() => EntryPoint.Swap(ref _count, ref _limit);

            public void Double() => EntryPoint.AddBoth(ref _count, ref _count);

            public void Rename(string name) => EntryPoint.Rename(ref _named, name);

            public void Resize(int size) => EntryPoint.AddTo(ref _named.Size, size);

            public bool Parse(string text) => int.TryParse(text, out _count);

            public ref int Larger() => ref EntryPoint.Larger(ref _count, ref _limit);

            public int Next() => Interlocked.Increment(ref _count);

            public int Spanned()
            {
                var span = MemoryMarshal.CreateSpan(ref _count, 1);
                span[0] += 5;
                return span[0];
            }
        }

        public static class EntryPoint
        {
            private static readonly object s_gate = new();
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
                        0 => Odd(List(even ? 9 : 0), last: -1).ToString(),
                        1 => Odd(even ? null : List(1), last: -1).ToString(),
                        2 => Odd(List(9), last: even ? 1 : 9).ToString(),
                        3 => Changed(List(6), even ? 3 : 50),
                        4 => Changed(List(4), even ? 0 : 1),
                        5 => Twice(OddList(List(7)), even),
                        6 => Grid(List(3), List(even ? 3 : 0)),
                        7 => Words(even),
                        8 => Collections(even ? 6 : 1),
                        9 => InLock(Numbers(even ? 7 : 0), s_gate, refused: -1, last: -1) + Held(),
                        10 => InLock(Numbers(7), s_gate, refused: -1, last: even ? 1 : 50) + Held(),
                        11 => InLock(Numbers(5), s_gate, refused: even ? 0 : 8, last: -1) + Held(),
                        12 => InLock(Numbers(5), even ? null : s_gate, refused: -1, last: -1) + Held(),
                        13 => ConsumerThrows(even),
                        14 => TwoLocks(even ? 4 : 1) + Held(),
                        15 => Lookups(even ? 5 : 0),
                        16 => Tallied(even ? 3 : 0),
                        17 => Interrupted(even ? 4 : 0),
                        18 => Aliased(even ? 7 : 200),
                        19 => Renamed(even),
                        20 => Parsed(even ? "42" : "none"),
                        21 => Atomic(even ? 5 : -1),
                        22 => InALoop(even ? 4 : 1),
                        23 => Sum(OddList(List(9)).Where(static number => number > 1).Select(static number => number * 2)).ToString(),
                        24 => Refilled(List(3), even),
                        25 => ByHand(List(even ? 4 : 0)),
                        26 => WrittenBeforeTheThrow(even ? 2 : 0),
                        27 => ListInLock(List(even ? 5 : 1)) + Held(),
                        28 => Structs(even),
                        29 => Counted(even ? 3 : 0),
                        30 => ArrayInLock(Numbers(even ? 6 : 0), last: 1) + Held(),
                        31 => ArrayInLock(even ? null : Numbers(1), last: -1) + Held(),
                        32 => ClearedOnTheWayOut(even ? 3 : 0, read: false),
                        33 => ClearedOnTheWayOut(even ? 3 : 0, read: true),
                        34 => ClearedEachTime(even ? 5 : 1),
                        35 => ClearedAndThrown(even ? 2 : 0).ToString(),
                        _ => ClearedInANestedOne(even),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + exception switch
                    {
                        RefusedException => exception.Message,
                        ArgumentNullException => "nothing to use",
                        InvalidOperationException => "changed",
                        NullReferenceException => "nothing to read",
                        _ => "another",
                    } + Held());
                }
                var hash = 17;
                foreach (var character in s_log) hash = unchecked(hash * 31 + character);
                return hash;
            }

            private static void Log(string text) => s_log += text + ";";

            private static string Held() => Monitor.IsEntered(s_gate) ? " held" : " free";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Numbers(int count)
            {
                var numbers = new int[count];
                for (var index = 0; index < count; index++) numbers[index] = index * 7 % 10;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> List(int count) => new(Numbers(count));

            public static void AddTo(ref int count, int more) => count += more;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void AddThenThrow(ref int count, int more)
            {
                count += more;
                if (more != 0) throw new RefusedException("added " + more);
                count++;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Swap(ref int left, ref int right) => (left, right) = (right, left);

            // Two addresses of one field see each other's writes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void AddBoth(ref int left, ref int right)
            {
                left += right;
                right += left;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Rename(ref Named named, string name)
            {
                named.Name = name + named.Name;
                named.Size += name.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static ref int Larger(ref int left, ref int right) => ref left > right ? ref left : ref right;

            private static IEnumerable<int> OddList(List<int> numbers)
            {
                foreach (var number in numbers) if ((number & 1) != 0) yield return number;
            }

            private static IEnumerable<int> All(List<int> numbers)
            {
                foreach (var number in numbers) yield return number;
            }

            private static IEnumerable<int> Locked(int[] numbers, object gate, int refused)
            {
                Log("before" + Held());
                lock (gate)
                {
                    Log("in" + Held());
                    foreach (var number in numbers)
                    {
                        if (number == refused) throw new RefusedException("refused " + number);
                        yield return number;
                    }
                }
                Log("after" + Held());
            }

            private static IEnumerable<int> LockedArray(int[] numbers, object gate)
            {
                lock (gate) foreach (var number in numbers) yield return number;
            }

            private static IEnumerable<int> LockedList(List<int> numbers, object gate)
            {
                lock (gate) foreach (var number in numbers) yield return number;
            }

            private static IEnumerable<int> Found(Dictionary<int, int> map, int count)
            {
                for (var key = 0; key < count; key++)
                {
                    if (!map.TryGetValue(key, out var value))
                    {
                        yield return -key;
                        Log("none " + value);
                        continue;
                    }
                    yield return value;
                    Log("was " + value);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Sum(IEnumerable<int> numbers)
            {
                long sum = 0;
                foreach (var number in numbers) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Odd(List<int> numbers, int last)
            {
                long sum = 0;
                foreach (var number in OddList(numbers))
                {
                    sum = sum * 10 + number;
                    if (number == last) break;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long InLock(int[] numbers, object gate, int refused, int last)
            {
                long sum = 0;
                foreach (var number in Locked(numbers, gate, refused))
                {
                    sum = sum * 10 + number;
                    if (number == last) break;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ArrayInLock(int[] numbers, int last)
            {
                long sum = 0;
                foreach (var number in LockedArray(numbers, s_gate))
                {
                    sum = sum * 10 + number;
                    if (number == last) break;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ListInLock(List<int> numbers)
            {
                long sum = 0;
                foreach (var number in LockedList(numbers, s_gate)) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(List<int> numbers, int at)
            {
                var text = "";
                foreach (var number in All(numbers))
                {
                    text += number + ",";
                    Log("got " + number);
                    if (numbers.Count > at && text.Length > at) numbers.Add(9);
                }
                return text;
            }

            // The query's two loops start over, and only the first is broken off.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Twice(IEnumerable<int> query, bool broken)
            {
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
            private static string Grid(List<int> rows, List<int> columns)
            {
                static IEnumerable<(int Row, int Column)> Cells(List<int> rows, List<int> columns)
                {
                    foreach (var row in rows) foreach (var column in columns) yield return (row, column);
                }
                var text = "";
                foreach (var (row, column) in Cells(rows, columns)) text += row + ":" + column + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Words(bool all)
            {
                static IEnumerable<string> Long(List<string> words, bool all)
                {
                    foreach (var word in words) if (all || word.Length > 2) yield return word;
                }
                var text = "";
                foreach (var word in Long(["one", "an", "none", "at"], all)) text += word + word.Length;
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Collections(int count)
            {
                static IEnumerable<int> Each(HashSet<int> set, Dictionary<int, int> map, Queue<int> queue, Stack<int> stack, LinkedList<int> links)
                {
                    foreach (var value in set) yield return value;
                    foreach (var (key, value) in map) yield return key * 10 + value;
                    foreach (var value in map.Values) yield return value;
                    foreach (var value in queue) yield return value;
                    foreach (var value in stack) yield return value;
                    foreach (var value in links) yield return value;
                }
                var numbers = Numbers(count);
                var text = "";
                foreach (var value in Each([.. numbers], numbers.ToDictionary(static number => number + 1), new(numbers), new(numbers), new(numbers)))
                {
                    text += value + ",";
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ConsumerThrows(bool list)
            {
                var text = "";
                try
                {
                    foreach (var number in list ? LockedList(List(4), s_gate) : Locked(Numbers(4), s_gate, refused: -1))
                    {
                        text += number + Held();
                        if (number == 7) throw new RefusedException("consumer after " + text);
                    }
                }
                finally
                {
                    Log("left" + Held());
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoLocks(int count)
            {
                static IEnumerable<int> Nested(object outer, object inner, int count)
                {
                    lock (outer)
                    {
                        yield return 1;
                        lock (inner)
                        {
                            for (var index = 0; index < count; index++) yield return Monitor.IsEntered(inner) ? 2 : 3;
                        }
                        yield return Monitor.IsEntered(inner) ? 4 : 5;
                    }
                }
                var other = new object();
                var text = "";
                // The same gate again in the loop: a lock may be taken twice.
                foreach (var number in Nested(s_gate, other, count)) lock (s_gate) text += number;
                return text + Monitor.IsEntered(other);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Lookups(int count)
            {
                var map = new Dictionary<int, int> { [1] = 10, [3] = 30 };
                var text = "";
                foreach (var value in Found(map, count))
                {
                    text += value + ",";
                    map[4] = 40;
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Tallied(int count)
            {
                var tally = new Tally(5);
                for (var index = 0; index < count; index++) tally.Add(index);
                tally.Swap();
                tally.Add(1);
                return tally.Count + "," + tally.Limit;
            }

            // What the callee wrote before it threw is there.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Interrupted(int more)
            {
                var tally = new Tally(5);
                try
                {
                    tally.AddThenThrow(more);
                }
                catch (RefusedException exception)
                {
                    Log(exception.Message + " to " + tally.Count);
                }
                return tally.Count.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Aliased(int start)
            {
                var tally = new Tally(start);
                tally.Double();
                tally.Larger() = 1;
                return tally.Count + "," + tally.Limit;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Renamed(bool again)
            {
                var tally = new Tally(1);
                tally.Rename("a");
                if (again) tally.Rename("bc");
                tally.Resize(10);
                return tally.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Parsed(string text)
            {
                var tally = new Tally(7);
                return tally.Parse(text) + "," + tally.Count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Atomic(int start)
            {
                var tally = new Tally(start);
                return tally.Next() + "," + tally.Spanned() + "," + tally.Count + "," + tally.Limit;
            }

            // Each time round makes a new object: nothing the last one lent out may show in it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop(int rounds)
            {
                var text = "";
                for (var round = 0; round < rounds; round++)
                {
                    var tally = new Tally(round);
                    if (round != 2) tally.Add(10);
                    else tally.Rename("x");
                    text += tally.Count + tally.Name + ",";
                    foreach (var number in OddList(List(round + 2))) text += number;
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Refilled(List<int> numbers, bool cleared)
            {
                var query = OddList(numbers);
                var text = Sum(query) + ",";
                if (cleared) numbers.Clear();
                numbers.Add(5);
                return text + Sum(query);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ByHand(List<int> numbers)
            {
                var text = "";
                var each = OddList(numbers).GetEnumerator();
                while (each.MoveNext()) text += each.Current + ",";
                text += each.MoveNext() ? "more" : "done";
                each.Dispose();
                each.Dispose();
                return text + (each.MoveNext() ? "more" : "done");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string WrittenBeforeTheThrow(int more)
            {
                static IEnumerable<int> Counting(int more)
                {
                    var count = 1;
                    try
                    {
                        yield return count;
                        AddThenThrow(ref count, more);
                        yield return count;
                    }
                    finally
                    {
                        Log("count " + count);
                    }
                }
                var text = "";
                foreach (var number in Counting(more)) text += number + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Structs(bool grown)
            {
                static IEnumerable<int> Sizes(List<Named> all, bool grown)
                {
                    foreach (var named in all)
                    {
                        var kept = named;
                        if (grown) Rename(ref kept, "x");
                        yield return kept.Size;
                        Log(kept.Name);
                    }
                }
                var text = "";
                foreach (var size in Sizes([new("one", 1), new("two", 2)], grown)) text += size + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Counted(int more)
            {
                static IEnumerable<int> Steps(int more)
                {
                    var (low, high) = (0, more);
                    while (low <= high)
                    {
                        yield return low;
                        AddTo(ref low, 1);
                        if (low == 2) Swap(ref low, ref high);
                        yield return high;
                    }
                }
                var text = "";
                foreach (var step in Steps(more)) text += step + ",";
                return text;
            }

            // The exception is caught outside the finally, and what it cleared is read, or not.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ClearedOnTheWayOut(int refused, bool read)
            {
                var named = new Named("kept", refused);
                var total = 0;
                try
                {
                    try
                    {
                        foreach (var number in Numbers(4))
                        {
                            total += number + named.Size;
                            if (number == 4 && refused != 0) throw new RefusedException("refused " + total);
                        }
                    }
                    finally
                    {
                        named = default;
                    }
                }
                catch (RefusedException exception)
                {
                    Log(exception.Message);
                }
                return total + (read ? named.Name + named.Size : "");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ClearedEachTime(int rounds)
            {
                var text = "";
                var named = new Named("start", 1);
                for (var round = 0; round < rounds; round++)
                {
                    try
                    {
                        if (round == 1) continue;
                        if (round == 3) break;
                        named.Size += round;
                        text += named.Name + named.Size + ",";
                    }
                    finally
                    {
                        named = default;
                    }
                }
                return text;
            }

            // Nothing is left of the finally, and the exception still goes on.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ClearedAndThrown(int more)
            {
                var named = new Named("one", 1);
                try
                {
                    AddThenThrow(ref named.Size, more);
                    return named.Size;
                }
                finally
                {
                    named = default;
                }
            }

            // The outer finally reads what the inner one cleared.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ClearedInANestedOne(bool throws)
            {
                var named = new Named("inner", 7);
                try
                {
                    try
                    {
                        Log(named.Name);
                        if (throws) throw new RefusedException("inner");
                    }
                    finally
                    {
                        named = default;
                    }
                    return "done";
                }
                finally
                {
                    Log("outer " + (named.Name ?? "nothing") + named.Size);
                    named = new("last", 1);
                }
            }
        }
        """;
}

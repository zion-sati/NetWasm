// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Collections of a known class read through an interface, against desktop .NET: queries over a List, a HashSet and a
// Dictionary, whose enumerators are structs in a box, or one shared object where the collection is empty. The calls become
// the class's own and the box a local, so an empty collection, one changed during the loop, an enumerator disposed early
// and a delegate that throws must do what they did. So must a class that hides GetEnumerator or implements it again, a
// method only the interface has, and two boxes of one struct. LINQ's methods that take a lambda, such as Sum and Max, get a
// copy for it that knows the class as well; they are asked for an extended List and for a source of two possible classes
// too. Every step is logged. The levels are named, as None and O0 replace nothing.
public sealed class HeldCollectionCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CollectionsReadThroughAnInterfaceMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("HeldCollections", "NetWasm.Correctness.HeldCollections", Source, [.. Enumerable.Range(0, 86)])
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

        namespace NetWasm.Correctness.HeldCollections;

        public sealed class RefusedException(string message) : Exception(message);

        public sealed class Order(int price)
        {
            public int Price = price;
        }

        // A collection as the library's are, whose enumerator says when it is disposed. Rows<int> is extended, Rows<string> is not.
        public class Rows<T>(params T[] items) : IEnumerable<T>
        {
            private readonly T[] _items = items;

            public Enumerator GetEnumerator() => new(_items);

            IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            public struct Enumerator(T[] items) : IEnumerator<T>
            {
                private int _index = -1;

                public T Current => items[_index];

                object IEnumerator.Current => Current;

                public bool MoveNext() => ++_index < items.Length;

                public void Reset() => _index = -1;

                public void Dispose() => EntryPoint.Log("disposed at " + _index);
            }
        }

        // It implements the interface again.
        public sealed class LastFirst(params int[] items) : Rows<int>(items), IEnumerable<int>
        {
            IEnumerator<int> IEnumerable<int>.GetEnumerator()
            {
                foreach (var item in Enumerable.Reverse(new List<int>(this.ToTheEnd()))) yield return item;
            }

            private IEnumerable<int> ToTheEnd()
            {
                foreach (var item in (Rows<int>)this) yield return item;
            }
        }

        // It hides the method, which the interface doesn't see.
        public sealed class Hiding(params int[] items) : Rows<int>(items)
        {
            public new IEnumerator<int> GetEnumerator() => throw new RefusedException("hidden");
        }

        public class Plain : Rows<int>
        {
            public Plain() : base(4, 5, 6) { }
        }

        public interface IStep
        {
            int Next();

            // Only the interface has it, and it changes the box.
            int NextTwice()
            {
                Next();
                return Next();
            }
        }

        public struct Step(int start) : IStep
        {
            private int _at = start;

            public int Next() => ++_at;

            public override string ToString() => "at " + _at;
        }

        public struct Hidden(int start) : IStep
        {
            private int _at = start;

            int IStep.Next() => _at += 10;

            public int Next() => -1;
        }

        // The program extends List<string>, so a variable of that type may hold either.
        public sealed class Loud : List<string>, IEnumerable<string>
        {
            IEnumerator<string> IEnumerable<string>.GetEnumerator()
            {
                for (var index = 0; index < Count; index++) yield return this[index] + "!";
            }
        }

        // Its enumerator may not be there to get.
        public sealed class Unready(bool ready) : IEnumerable<int>
        {
            public IEnumerator<int> GetEnumerator()
            {
                EntryPoint.Log("asked");
                return ready ? new Rows<int>.Enumerator([1, 2, 3]) : throw new RefusedException("not ready");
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
                var even = (input & 1) == 0;
                try
                {
                    Log((input >> 1) switch
                    {
                        0 => Filtered(Set(even ? 9 : 0), last: -1).ToString(),
                        1 => Filtered(even ? null : Set(5), last: -1).ToString(),
                        2 => Filtered(Set(9), last: even ? 4 : 8).ToString(),
                        3 => Keys(Map(even ? 9 : 0)).ToString(),
                        4 => Values(Map(even ? 9 : 0)).ToString(),
                        5 => ChangedSet(Set(6), even ? 4 : 50),
                        6 => ChangedMap(Map(6), added: even),
                        7 => ChangedBeforeTheFirst(even ? 0 : 3),
                        8 => Total(Orders(even ? 5 : 0)).ToString(),
                        9 => Total(even ? null : Orders(1)).ToString(),
                        10 => TotalThatThrows(Orders(5), even ? 2 : 50),
                        11 => TotalThatAdds(Orders(4), even ? 1 : 3),
                        12 => Highest(Orders(even ? 5 : 0)).ToString(),
                        13 => Lowest(Orders(even ? 5 : 1)).ToString(),
                        14 => Skipped(List(12), even ? 10 : 20).ToString(),
                        15 => TwoLoops(Set(even ? 7 : 0)),
                        16 => Stored(Set(3), even),
                        17 => ReadAgain(even ? new Rows<int>(1, 2, 3) : new LastFirst(1, 2, 3)),
                        18 => ReadAgain(even ? new Hiding(1, 2, 3) : new Plain()),
                        19 => Names(even ? new Rows<string>("a", "b", "c") : new Rows<string>()),
                        20 => NamesUntil(new Rows<string>("a", "b", "c"), even ? "b" : "none"),
                        21 => ReadAgain(even ? Made<Plain>() : Activator.CreateInstance<Plain>()),
                        22 => Steps(even ? 3 : 0),
                        23 => StepsOfTheInterface(even ? 5 : 1),
                        24 => TwoBoxes(even ? 1 : 100),
                        25 => MaybeStepped(even),
                        26 => BoxedAgain(even ? 4 : 1),
                        27 => HiddenSteps(even ? 2 : 0),
                        28 => Nested(Set(even ? 5 : 0), Orders(3)),
                        29 => ReadUnready(new Unready(ready: even)),
                        30 => CaughtAtTheStart(new Unready(ready: even)),
                        31 => DisposedUnread(Set(4), read: even),
                        32 => Rounds(Set(5), even ? 3 : 1),
                        33 => TotalOfSet(Set(even ? 6 : 0)),
                        34 => TotalOfMap(Map(even ? 6 : 0)),
                        35 => TotalOfEither(even),
                        36 => Letters(even ? new List<string> { "a", "bcd" } : new Loud { "a", "bcd" }),
                        37 => Tops(Orders(even ? 5 : 0)),
                        38 => Overflows(Orders(3), even ? int.MaxValue : 1),
                        39 => OneLambdaForTwo(Orders(even ? 4 : 0), Set(3)),
                        40 => TotalOfChangedSet(Set(5), even ? 2 : 50),
                        41 => Checks(Orders(5), Set(even ? 5 : 0)),
                        _ => TotalOfRows(even ? new Rows<int>(1, 2, 3) : null),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + exception switch
                    {
                        RefusedException => exception.Message,
                        ArgumentNullException => "nothing to use",
                        InvalidOperationException => "changed or empty",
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
            private static HashSet<int> Set(int count)
            {
                var set = new HashSet<int>();
                for (var item = 1; item <= count; item++) set.Add(item);
                return set;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Dictionary<int, int> Map(int count)
            {
                var map = new Dictionary<int, int>();
                for (var item = 1; item <= count; item++) map.Add(item, item * item);
                return map;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<int> List(int count)
            {
                var list = new List<int>();
                for (var item = 1; item <= count; item++) list.Add(item);
                return list;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<Order> Orders(int count)
            {
                var orders = new List<Order>();
                for (var item = 1; item <= count; item++) orders.Add(new Order(item * 7 % 11));
                return orders;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Filtered(HashSet<int> set, int last)
            {
                var sum = 0;
                foreach (var item in set.Where(static item => item > 3))
                {
                    Log("item " + item);
                    if (item == last) break;
                    sum += item;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Keys(Dictionary<int, int> map)
            {
                var sum = 0;
                foreach (var pair in map.Where(static pair => pair.Value > 3)) sum += pair.Key;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Values(Dictionary<int, int> map)
            {
                var sum = 0;
                foreach (var value in map.Values.Where(static value => value > 3)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedSet(HashSet<int> set, int at)
            {
                var sum = 0;
                try
                {
                    foreach (var item in set.Where(static item => item > 1))
                    {
                        sum += item;
                        if (item == at) set.Add(99);
                    }
                }
                catch (InvalidOperationException)
                {
                    return "changed after " + sum;
                }
                return "all " + sum;
            }

            // A new value for a key that is there is no change, a new key is.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedMap(Dictionary<int, int> map, bool added)
            {
                var sum = 0;
                try
                {
                    foreach (var pair in map.Where(static pair => pair.Key > 1))
                    {
                        sum += pair.Value;
                        map[added ? pair.Key + 100 : pair.Key] = 0;
                    }
                }
                catch (InvalidOperationException)
                {
                    return "changed after " + sum;
                }
                return "all " + sum;
            }

            // The enumerator of an empty collection sees no change.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedBeforeTheFirst(int count)
            {
                var set = Set(count);
                IEnumerable<int> held = set;
                using var enumerator = held.GetEnumerator();
                set.Add(50);
                return enumerator.MoveNext() ? "one" : "none";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Total(List<Order> orders) => orders.Sum(static order => order.Price);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TotalThatThrows(List<Order> orders, int at)
            {
                var seen = 0;
                try
                {
                    return "total " + orders.Sum(order => ++seen == at ? throw new RefusedException("refused") : order.Price);
                }
                catch (RefusedException)
                {
                    return "refused after " + seen;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TotalThatAdds(List<Order> orders, int at)
            {
                var seen = 0;
                try
                {
                    return "total " + orders.Sum(order =>
                    {
                        if (seen++ == at) orders.Add(new Order(1));
                        return order.Price;
                    });
                }
                catch (InvalidOperationException)
                {
                    return "changed after " + seen;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Highest(List<Order> orders) => orders.Max(static order => order.Price);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lowest(List<Order> orders) => orders.Min(static order => order.Price);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Skipped(List<int> list, int count)
            {
                var sum = 0;
                foreach (var item in list.Skip(count)) sum += item;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoLoops(HashSet<int> set)
            {
                var query = set.Where(static item => item > 2);
                var sum = 0;
                foreach (var item in query) sum += item;
                foreach (var item in query) sum = sum * 3 + item;
                return sum.ToString();
            }

            private static IEnumerable<int> Doubled(IEnumerable<int> source)
            {
                foreach (var item in source) yield return item * 2;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadUnready(Unready rows)
            {
                var text = "";
                foreach (var row in rows.Where(static row => row != 2)) text += row + ",";
                foreach (var row in Doubled(rows)) text += row + ",";
                return text;
            }

            // The catch reads what was written before the enumerator was asked for.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CaughtAtTheStart(Unready rows)
            {
                var at = 0;
                try
                {
                    at = 1;
                    foreach (var row in Doubled(rows)) at = at * 5 + row;
                    at += 1000;
                }
                catch (RefusedException)
                {
                    return "refused at " + at;
                }
                return "read to " + at;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string DisposedUnread(HashSet<int> set, bool read)
            {
                var sum = 0;
                using (var items = Doubled(set).GetEnumerator())
                {
                    while (read && items.MoveNext()) sum += items.Current;
                }
                return sum.ToString();
            }

            // One loop, entered again after it ended and after it was left early.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Rounds(HashSet<int> set, int rounds)
            {
                var sum = 0;
                for (var round = 0; round < rounds; round++)
                {
                    foreach (var item in Doubled(set))
                    {
                        if (round == 1 && item == 6) break;
                        sum = sum * 3 + item;
                    }
                }
                return sum.ToString();
            }

            // The query reads the collection when it runs.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Stored(HashSet<int> set, bool cleared)
            {
                var query = set.Where(static item => item != 2);
                if (cleared) set.Clear();
                else set.Add(7);
                var sum = 0;
                foreach (var item in query) sum += item;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadAgain(Rows<int> rows)
            {
                var text = "";
                foreach (var row in rows.Where(static row => row != 2)) text += row + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Made<T>() where T : new() => new T();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Names(Rows<string> rows)
            {
                var text = "";
                foreach (var row in rows.Where(static row => row != "b")) text += row + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NamesUntil(Rows<string> rows, string last)
            {
                IEnumerable<string> held = rows;
                var text = "";
                foreach (var row in held)
                {
                    text += row + ",";
                    if (row == last) return text;
                }
                return text + "all";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Steps(int count)
            {
                IStep step = new Step(count);
                for (var round = 0; round < count; round++) step.Next();
                return step.Next().ToString() + step;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string StepsOfTheInterface(int start)
            {
                IStep step = new Step(start);
                var second = step.NextTwice();
                return second + "," + step.Next();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoBoxes(int start)
            {
                var step = new Step(start);
                IStep first = step;
                step.Next();
                IStep second = step;
                first.Next();
                return first.Next() + "," + second.Next() + "," + step.Next();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MaybeStepped(bool made)
            {
                IStep step = null;
                try
                {
                    if (made) step = new Step(8);
                    Log("made " + made);
                }
                finally
                {
                    if (step != null) Log("step " + step.Next());
                }
                return step != null ? step.Next().ToString() : "none";
            }

            // A box a round, of a struct that goes on changing.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BoxedAgain(int rounds)
            {
                var step = new Step(0);
                var text = "";
                for (var round = 0; round < rounds; round++)
                {
                    IStep boxed = step;
                    boxed.Next();
                    text += boxed.Next() + ",";
                    step.Next();
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string HiddenSteps(int start)
            {
                IStep step = new Hidden(start);
                step.Next();
                return step.Next().ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TotalOfSet(HashSet<int> set) => set.Sum(static item => item * 3) + " " + set.Sum(static item => (long)item) + " " +
                set.Sum(static item => item > 2 ? item : (int?)null);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TotalOfMap(Dictionary<int, int> map) =>
                map.Sum(static pair => pair.Key + pair.Value) + " " + map.Values.Sum(static value => value * 2) + " " + map.Keys.Sum(static key => key);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TotalOfEither(bool list)
            {
                IEnumerable<int> items = list ? List(4) : Set(5);
                return items.Sum(static item => item * 5) + " " + items.Max(static item => item);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Letters(List<string> words) => words.Sum(static word => word.Length) + " " + words.Max(static word => word.Length);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Tops(List<Order> orders) => (orders.Max(static order => (int?)order.Price)?.ToString() ?? "none") + " " +
                (orders.Min(static order => order.Price.ToString()) ?? "none") + " " + orders.Max(static order => order.Price * 0.5);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Overflows(List<Order> orders, int more)
            {
                var seen = 0;
                try
                {
                    return orders.Sum(order => { seen++; return more; }).ToString();
                }
                catch (OverflowException)
                {
                    return "too much after " + seen;
                }
            }

            // Each call gets the lambda from the same local, and a source of its own class.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OneLambdaForTwo(List<Order> orders, HashSet<int> set)
            {
                var calls = 0;
                Func<int, int> counted = item => item + ++calls;
                return orders.Select(static order => order.Price).ToList().Sum(counted) + " " + set.Sum(counted) + " " + calls;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TotalOfChangedSet(HashSet<int> set, int at)
            {
                var seen = 0;
                try
                {
                    return "total " + set.Sum(item =>
                    {
                        if (seen++ == at) set.Add(90);
                        return item;
                    });
                }
                catch (InvalidOperationException)
                {
                    return "changed after " + seen;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Checks(List<Order> orders, HashSet<int> set) =>
                orders.Count(static order => order.Price > 5) + " " + set.Any(static item => item > 3) + " " + set.All(static item => item < 5) + " " +
                set.FirstOrDefault(static item => item > 2) + " " + orders.Aggregate(1, static (product, order) => product * (order.Price + 1));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TotalOfRows(Rows<int> rows) => "total " + rows.Sum(static row => row * 2);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(HashSet<int> set, List<Order> orders)
            {
                var sum = 0;
                foreach (var item in set.Where(static item => item > 1)) sum += item * orders.Sum(order => order.Price + item);
                return sum.ToString();
            }
        }
        """;
}

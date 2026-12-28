// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Lambdas and method groups of generic methods and types, whose delegates C# keeps in a field of a generic class, one for each
// instantiation, against desktop .NET. Every case runs for more than one type and reads each delegate again after the others are
// made, and what a lambda answers depends on its type, so a delegate of another instantiation changes the result.
public sealed class GenericLambdaCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LambdasOfGenericCodeMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("GenericLambdas", "NetWasm.Correctness.GenericLambdas", Source, [.. Enumerable.Range(0, 26)])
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
        using System.Numerics;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.GenericLambdas;

        public struct Cell(int value) : IComparable<Cell>
        {
            public int Value = value;
            public int CompareTo(Cell other) => Value.CompareTo(other.Value);
            public override string ToString() => "c" + Value;
        }

        public sealed class Item(int value) : IComparable<Item>
        {
            public int Value = value;
            public int CompareTo(Item other) => Value.CompareTo(other.Value);
            public override string ToString() => "i" + Value;
        }

        // Its static constructor runs once for each T, when the first lambda of it is asked for.
        public static class Counted<T>
        {
            public static readonly int Order = EntryPoint.Started(EntryPoint.Name<T>());
            public static Func<T, bool> Of() => static item => item.ToString().Length > Order;
        }

        public class Outer<T> where T : IComparable<T>
        {
            public class Inner<U> where U : IComparable<U>
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static string Both<V>(List<T> first, List<U> second, List<V> third, T low, U high, V middle) where V : IComparable<V>
                {
                    var text = "";
                    foreach (var item in first.Where(item => item.CompareTo(low) > 0 && typeof(V) != typeof(string))) text += item;
                    foreach (var item in second.Where(item => item.CompareTo(high) < 0 && typeof(T) != typeof(Item))) text += item;
                    foreach (var item in third.Where(static item => item is not null && EntryPoint.Name<T>().Length + EntryPoint.Name<U>().Length > 8)) text += item;
                    return text + ";";
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static string Plain(List<T> first, List<U> second)
                {
                    var text = "";
                    foreach (var item in first.Where(static item => item.ToString().Length > EntryPoint.Name<U>().Length - 4)) text += item;
                    foreach (var item in second.Where(static item => item.ToString().Length > EntryPoint.Name<T>().Length - 4)) text += item;
                    return text + ";";
                }
            }

            public string Name = EntryPoint.Name<T>();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public string Method<U>(List<T> items, List<U> others, T low) where U : IComparable<U>
            {
                var text = "";
                foreach (var item in items.Where(item => item.CompareTo(low) > 0 && Name.Length > 2)) text += item;
                foreach (var item in others.Where(static item => item.ToString().Length > EntryPoint.Name<T>().Length - 4)) text += item;
                return text + ";";
            }
        }

        public static class EntryPoint
        {
            private static string log = "";
            private static readonly List<Delegate> kept = [];
            private static readonly List<int> ints = [5, 12, 7, 130, 18, 2, 9];
            private static readonly List<Cell> cells = [new(5), new(12), new(7), new(130), new(18), new(2), new(9)];
            private static readonly List<string> strings = ["b", "ab", "d", "abc", "c", "f", "ef"];
            private static readonly List<Item> items = [new(5), new(12), new(7), new(130), new(18), new(2), new(9)];

            public static int Trace() => 0;

            // A program's type names are in a file beside it, which the test's host does not load.
            public static string Name<T>() =>
                typeof(T) == typeof(int) ? "Int32" : typeof(T) == typeof(string) ? "String" : typeof(T) == typeof(Cell) ? "Cell" : typeof(T) == typeof(Item) ? "Item" : "List";

            public static int Started(string name)
            {
                log += "started " + name + ";";
                return 1;
            }

            public static int Run(int input)
            {
                log = "";
                kept.Clear();
                string text;
                try
                {
                    text = input switch
                    {
                        0 => Both(Numbers(ints), Numbers([5L, 1L, 7L]), Numbers([0.5, 1.5, 2.5]), Numbers(ints)),
                        1 => Both(Longer(ints), Longer(cells), Longer(strings), Longer(items), Longer(ints), Longer(items)),
                        2 => Both(Above(ints, 8), Above(cells, new(8)), Above(strings, "c"), Above(items, new(8)), Above(cells, new(12))),
                        3 => Both(InFor(ints, 8), InFor(cells, new(8)), InFor(strings, "c"), InFor(items, new(8)), InFor(ints, 1)),
                        4 => Both(PlainInFor(ints), PlainInFor(items), PlainInFor(cells), PlainInFor(strings)),
                        5 => Outer<int>.Inner<Cell>.Plain(ints, cells) + Outer<Cell>.Inner<Cell>.Plain(cells, cells) + Outer<string>.Inner<Cell>.Plain(strings, cells) + Outer<int>.Inner<Cell>.Plain(ints, cells),
                        6 => Outer<int>.Inner<Cell>.Plain(ints, cells) + Outer<int>.Inner<string>.Plain(ints, strings) + Outer<int>.Inner<Item>.Plain(ints, items) + Outer<int>.Inner<Cell>.Plain(ints, cells),
                        7 => Outer<int>.Inner<Item>.Both(ints, items, strings, 8, new(10), "") + Outer<Item>.Inner<Item>.Both(items, items, strings, new(8), new(10), "") + Outer<int>.Inner<Item>.Both(ints, items, cells, 8, new(10), new(1)),
                        8 => Outer<Item>.Inner<int>.Both(items, ints, cells, new(8), 10, new(1)) + Outer<Cell>.Inner<int>.Both(cells, ints, cells, new(8), 10, new(1)) + Outer<Item>.Inner<int>.Both(items, ints, cells, new(8), 10, new(1)),
                        9 => new Outer<int>().Method(ints, cells, 8) + new Outer<string>().Method(strings, cells, "c") + new Outer<int>().Method(ints, strings, 8) + new Outer<int>().Method(ints, cells, 8),
                        10 => Swapped<int, string>(ints, strings, 2) + Swapped<string, int>(strings, ints, 1),
                        11 => Swapped<Cell, Item>(cells, items, 3) + Swapped<Item, Cell>(items, cells, 2),
                        12 => Kept(ints) + Kept(strings) + Kept(ints) + Kept(items) + Kept(strings),
                        13 => Two(ints, 8) + Two(cells, new(8)) + Two(ints, 8),
                        14 => Group(ints) + Group(cells) + Group(strings) + Group(ints),
                        15 => string.Join(",", ints.Where(Counted<int>.Of())) + log + string.Join(",", items.Where(Counted<Item>.Of())) + string.Join(",", ints.Where(Counted<int>.Of())),
                        16 => Deeper(ints, 3),
                        17 => Deeper(items, 4),
                        18 => Empty<int>() + Empty<string>() + Empty<Item>(),
                        19 => Nothing(ints) + Nothing<string>(["a", null, "b"]) + Nothing<Item>([null, new(3)]) + Nothing(cells),
                        20 => string.Join(",", Yielded(ints, 8)) + string.Join(",", Yielded(cells, new(8))) + string.Join(",", Yielded(strings, "c")),
                        21 => Throws(ints, 12) + Throws(items, items[1]),
                        22 => Nested(ints, 5) + Nested(cells, new(5)) + Nested(ints, 5),
                        23 => Mapped<int, string>(ints, static x => x + "!") + Mapped<string, int>(strings, static x => x.Length) + Mapped<int, string>(ints, static x => x + "?"),
                        24 => Totals<int>([3, 4, 5]) + Totals([3.5, 4.5]) + Totals([3L, 4L, 5L]),
                        _ => Arrays([5, 12, 7]) + Arrays(["b", "ab"]) + Arrays([new Cell(5), new Cell(120)]),
                    };
                }
                catch (Exception exception)
                {
                    text = exception.Message;
                }
                var hash = 17;
                foreach (var character in log + text) hash = unchecked(hash * 31 + character);
                return hash;
            }

            private static string Both(params string[] parts) => string.Concat(parts);

            // T.One and typeof(T) are the instantiation's own.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Numbers<T>(List<T> list) where T : INumber<T>
            {
                var sum = T.Zero;
                foreach (var item in list.Where(static item => item > T.One + T.One)) sum += item;
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Longer<T>(List<T> list)
            {
                var text = "";
                foreach (var item in list.Where(static item => item.ToString().Length > (typeof(T).IsValueType ? 1 : 2) - (default(T) is null ? 1 : 0))) text += item;
                return text + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Above<T>(List<T> list, T low) where T : IComparable<T>
            {
                var text = "";
                foreach (var item in list.Where(item => item.CompareTo(low) > 0)) text += item;
                return text + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InFor<T>(List<T> list, T low) where T : IComparable<T>
            {
                var text = "";
                for (var round = 0; round < 3; round++)
                {
                    foreach (var item in list.Where(item => item.CompareTo(low) > 0)) text += item;
                    low = list[round];
                }
                return text + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PlainInFor<T>(List<T> list)
            {
                var text = "";
                for (var round = 0; round < 2; round++)
                {
                    foreach (var item in list.Where(static item => item.ToString().Length != (typeof(T) == typeof(Cell) ? 2 : 1))) text += item;
                }
                return text + ";";
            }

            // Each instantiation calls the one with its arguments the other way around, whose lambdas are other methods.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Swapped<A, B>(List<A> first, List<B> second, int depth)
            {
                var text = "";
                foreach (var item in first.Where(static item => item.ToString().Length > (typeof(A) == typeof(int) || typeof(B) == typeof(Cell) ? 1 : 2) - 1)) text += item;
                foreach (var item in second.Where(static item => item.ToString().Length < (typeof(A) == typeof(int) || typeof(B) == typeof(Cell) ? 2 : 3))) text += item;
                return text + (depth == 0 ? ";" : "/" + Swapped<B, A>(second, first, depth - 1));
            }

            // The delegate is handed on: it is one object for each T, whichever call asked for it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Kept<T>(List<T> list)
            {
                Func<T, bool> test = static item => item.ToString().Length > (typeof(T) == typeof(int) ? 1 : 2) - 1;
                var known = kept.Count(other => ReferenceEquals(other, test));
                kept.Add(test);
                return known + ":" + kept.OfType<Func<T, bool>>().Sum(one => list.Count(one)) + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Two<T>(List<T> list, T middle) where T : IComparable<T>
            {
                var text = "";
                foreach (var item in list.Where(static item => item.ToString().Length > 1)) text += item;
                foreach (var item in list.Where(item => item.CompareTo(middle) < 0)) text += item;
                foreach (var item in list.Where(static item => item.ToString().Length < 3)) text += item;
                return text + ";";
            }

            private static bool Short<T>(T item) => item.ToString().Length < (typeof(T) == typeof(Cell) ? 3 : 2);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Group<T>(List<T> list)
            {
                var text = "";
                for (var round = 0; round < 2; round++)
                {
                    foreach (var item in list.Where(Short<T>)) text += item;
                }
                return text + ";";
            }

            // Each depth is another type, List<List<T>> and so on, which only the recursion makes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Deeper<T>(List<T> list, int depth)
            {
                var count = 0;
                foreach (var item in list.Where(static item => item is not null && EntryPoint.Name<T>().Length > 3)) count++;
                foreach (var item in list.Where(item => $"{item}".Length > (depth & 1))) count += 100;
                return count + "," + (depth == 0 ? ";" : Deeper<List<T>>([list, null, list], depth - 1));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Empty<T>()
            {
                var count = 0;
                foreach (var item in new List<T>().Where(static item => item is not null)) count++;
                return count + EntryPoint.Name<T>() + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nothing<T>(List<T> list)
            {
                var count = 0;
                foreach (var item in list.Where(static item => EqualityComparer<T>.Default.Equals(item, default))) count++;
                return count + ";";
            }

            private static IEnumerable<T> Yielded<T>(List<T> list, T low) where T : IComparable<T>
            {
                foreach (var item in list.Where(static item => item.ToString().Length > 1).Where(item => item.CompareTo(low) > 0)) yield return item;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throws<T>(List<T> list, T bad)
            {
                var text = "";
                try
                {
                    foreach (var item in list.Where(item => EqualityComparer<T>.Default.Equals(item, bad) ? throw new InvalidOperationException(EntryPoint.Name<T>()) : true)) text += item;
                }
                catch (InvalidOperationException exception)
                {
                    text += exception.Message;
                }
                return text + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested<T>(List<T> list, T low) where T : IComparable<T>
            {
                var count = 0;
                foreach (var one in list.Where(item => item.CompareTo(low) > 0))
                {
                    foreach (var other in list.Where(item => item.CompareTo(one) < 0 && item.CompareTo(low) > 0)) count++;
                }
                return count + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Mapped<A, B>(List<A> list, Func<A, B> map)
            {
                var text = "";
                foreach (var item in list.Where(static item => item.ToString().Length > (typeof(B) == typeof(string) ? 1 : 0)).Select(map)) text += item;
                return text + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Totals<T>(List<T> list) where T : INumber<T> =>
                list.Select(static item => item * (T.One + T.One)).Aggregate(T.Zero, static (sum, item) => sum + item) + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Arrays<T>(T[] array)
            {
                var text = "";
                foreach (var item in array.Where(static item => item.ToString().Length > (typeof(T) == typeof(Cell) ? 2 : 1))) text += item;
                return text + ";";
            }
        }
        """;
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Queries that sort, against desktop .NET: up and down, by one key and by more, with the default comparer and with one of the
// program's, over keys of many types, and with equal keys, whose elements must keep their order. The sort gets a copy for each
// comparison, so what a key or a comparer throws, how often a comparer is asked, and a sort inside another's key must stay the
// same, as must the queries that sort only a part.
public sealed class SortedQueryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void SortedQueriesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("SortedQueries", "NetWasm.Correctness.SortedQueries", Source, [.. Enumerable.Range(0, 22)])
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
        using System.Globalization;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.SortedQueries;

        public sealed class RefusedException(string message) : Exception(message);

        public enum Size : byte { Small, Medium, Large }

        public sealed class Order(int id, int price, string name)
        {
            public int Id = id;
            public int Price = price;
            public string Name = name;
            public Size Size = (Size)(id % 3);
            public double Weight = id % 7 == 0 ? double.NaN : id % 5 == 0 ? -0.0 : (price - 20) / 4.0;
            public int? Discount = id % 4 == 0 ? null : price % 3;
        }

        // Compares as the numbers do, or the other way round, and says how often it was asked. It refuses one number.
        public sealed class Asked(int sign, int refused = -1) : IComparer<int>
        {
            public int Times;

            public int Compare(int x, int y)
            {
                Times++;
                if (x == refused || y == refused) throw new RefusedException("compared " + refused);
                return sign * x.CompareTo(y);
            }
        }

        // The last digit decides, so many numbers are equal.
        public sealed class ByLastDigit : IComparer<int>
        {
            public int Compare(int x, int y) => (x % 10) - (y % 10);
        }

        // A key that compares itself.
        public readonly struct Version(int major, int minor) : IComparable<Version>
        {
            public int CompareTo(Version other) => major != other.Major ? major.CompareTo(other.Major) : minor.CompareTo(other.Minor);

            private int Major => major;

            private int Minor => minor;
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Sorted(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            private static string Sorted(int input)
            {
                var orders = Orders(40);
                try
                {
                    return input switch
                    {
                        0 => Ids(orders.OrderBy(static order => order.Price)),
                        1 => Ids(orders.OrderByDescending(static order => order.Price)),
                        2 => Ids(orders.OrderBy(static order => order.Size).ThenBy(static order => order.Price)),
                        3 => Ids(orders.OrderByDescending(static order => order.Size).ThenByDescending(static order => order.Price)
                            .ThenBy(static order => order.Name, StringComparer.Ordinal)),
                        4 => Ids(orders.OrderBy(static order => order.Name, StringComparer.Ordinal)),
                        5 => Ids(orders.OrderByDescending(static order => order.Name, StringComparer.Ordinal).ThenBy(static order => order.Weight)),
                        6 => Ids(orders.OrderBy(static order => order.Weight)) + "|" + Ids(orders.OrderByDescending(static order => order.Weight)),
                        7 => Ids(orders.OrderBy(static order => order.Discount)) + "|" + Ids(orders.OrderByDescending(static order => order.Discount)),
                        8 => WithAsked(orders, 1),
                        9 => WithAsked(orders, -1),
                        10 => Ids(orders.OrderBy(static order => order.Id, new ByLastDigit())) + "|" +
                            Ids(orders.OrderByDescending(static order => order.Id, new ByLastDigit())),
                        11 => Ids(orders.OrderBy(static order => order.Id == 17 ? throw new RefusedException("key 17") : order.Price)),
                        12 => Ids(orders.OrderBy(static order => order.Id, new Asked(1, refused: 9))),
                        13 => Ids(orders.OrderBy(static order => order.Size).ThenBy(static order => order.Id, new Asked(1, refused: 6))),
                        14 => Parts(orders),
                        15 => Few(),
                        16 => Ids(orders.OrderBy(order => orders.OrderByDescending(static other => other.Price).First(other => other.Id != order.Id).Id - order.Id)),
                        17 => Ids(orders.OrderBy(static order => order.Price, Comparer<int>.Default)) + "|" + Ids(orders.OrderBy(static order => order.Price, null)),
                        18 => Ids(orders.OrderBy(static order => new Version(order.Price / 10, order.Id))) + "|" +
                            Ids(orders.OrderBy(static order => (decimal)order.Price / 3).ThenBy(static order => (long)-order.Id)),
                        19 => Long(3000),
                        20 => string.Join(" ", orders.Select(static order => order.Price).Order()) + "|" +
                            string.Join(" ", orders.Select(static order => order.Price).OrderDescending()),
                        _ => Stopped(orders),
                    };
                }
                catch (InvalidOperationException error) when (error.InnerException is RefusedException inner)
                {
                    return "refused inside: " + inner.Message;
                }
                catch (RefusedException error)
                {
                    return "refused: " + error.Message;
                }
            }

            private static List<Order> Orders(int count)
            {
                var orders = new List<Order>();
                var next = 7;
                for (var id = 0; id < count; id++)
                {
                    next = ((next * 73) + 41) % 1009;
                    orders.Add(new Order(id, next % 25, id % 6 == 0 ? null : "n" + (next % 11)));
                }
                return orders;
            }

            private static string Ids(IEnumerable<Order> orders) => string.Join(" ", orders.Select(static order => order.Id));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string WithAsked(List<Order> orders, int sign)
            {
                var asked = new Asked(sign);
                var ids = Ids(orders.OrderBy(static order => order.Price, asked));
                return ids + " asked " + asked.Times;
            }

            // What needs only a part of the order.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Parts(List<Order> orders)
            {
                var sorted = orders.OrderBy(static order => order.Price).ThenByDescending(static order => order.Id);
                return sorted.First().Id + " " + sorted.Last().Id + " " + sorted.ElementAt(11).Id + " " + sorted.First(static order => order.Id > 30).Id + "|" +
                    Ids(sorted.Take(5)) + "|" + Ids(sorted.Skip(33)) + "|" + Ids(sorted.Skip(9).Take(6)) + "|" + Ids(sorted.Take(new Range(3, 7))) + "|" +
                    sorted.Count() + " " + Ids(sorted.ToArray()) + "|" + Ids(sorted.ToList());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Few()
            {
                var text = "";
                for (var count = 0; count < 5; count++)
                {
                    var orders = Orders(count);
                    text += Ids(orders.OrderBy(static order => order.Price)) + ";" + Ids(orders.OrderByDescending(static order => order.Price)) + ";" +
                        Ids(orders.OrderBy(static order => order.Size).ThenBy(static order => order.Price)) + "|";
                }
                return text;
            }

            // Long enough for each way the sort can go on, with numbers in order, the other way round and mixed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Long(int count)
            {
                var numbers = Enumerable.Range(0, count).ToArray();
                return Hash(numbers.OrderBy(static number => number)) + " " + Hash(numbers.OrderBy(static number => -number)) + " " +
                    Hash(numbers.OrderByDescending(static number => number * 7919 % 1013)) + " " + Hash(numbers.OrderBy(static number => number & 1)) + " " +
                    Hash(numbers.OrderBy(static number => number % 100).ThenByDescending(static number => number * 31 % 97)) + " " +
                    Hash(numbers.OrderBy(static number => (number * 7919 % 1013).ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal));
            }

            private static uint Hash(IEnumerable<int> numbers)
            {
                var hash = 17u;
                foreach (var number in numbers) hash = (hash * 31) + (uint)number;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Stopped(List<Order> orders)
            {
                var text = "";
                foreach (var order in orders.OrderBy(static order => order.Price))
                {
                    if (order.Price > 12) break;
                    text += order.Id + ",";
                }
                return text;
            }
        }
        """;
}

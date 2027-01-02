// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Lambdas and method groups a query runs in line, whose cached delegate is then not made, against desktop .NET: beside code that
// takes the same delegate, tests a cache of its own for null, or runs static constructors.
public sealed class UnusedCachedDelegateCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void DelegatesNobodyTakesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("UnusedCachedDelegates", "NetWasm.Correctness.UnusedCachedDelegates", Source, [.. Enumerable.Range(0, 16)])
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

        namespace NetWasm.Correctness.UnusedCachedDelegates;

        // Its lambdas run in its static constructor, before and after other code of the type.
        public static class Early
        {
            public static readonly int First = EntryPoint.Sum(EntryPoint.Numbers.Where(static x => x > 6)) + EntryPoint.Mark("early");
            public static readonly Func<int, bool> Taken = static x => x < 6;
            public static readonly int Second = Total();
            private static int Total()
            {
                var total = 0;
                foreach (var x in EntryPoint.Numbers.Where(Taken)) total += x;
                foreach (var x in EntryPoint.Numbers.Where(static x => x % 5 == 0)) total += 100 * x;
                return total;
            }
        }

        public class Box<T> where T : IComparable<T>
        {
            public static Func<T, bool> Pick() => static x => x.ToString().Length > 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static string InLine(List<T> list)
            {
                var text = "";
                foreach (var x in list.Where(Pick())) text += x + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static string PassedOn(List<T> list) => string.Join("|", EntryPoint.Kept(Pick(), list));
        }

        public static class EntryPoint
        {
            public static readonly List<int> Numbers = [5, 12, 7, 130, 18, 2, 9];
            private static readonly List<string> strings = ["b", "ab", "d", "abc"];
            private static string log = "";
            private static Func<int, bool> own;
            private static Func<int, bool> second;

            public static int Trace() => 0;

            public static int Mark(string text)
            {
                log += text + ";";
                return 1;
            }

            public static int Sum(IEnumerable<int> numbers)
            {
                var sum = 0;
                foreach (var x in numbers) sum += x;
                return sum;
            }

            public static int Run(int input)
            {
                log = "";
                var text = input switch
                {
                    // One lambda in two methods, one of which passes it on; in either order, and again.
                    0 => InLine(Numbers) + PassedOn(Numbers) + InLine(Numbers) + ReferenceEquals(Pick(), Pick()),
                    1 => Taken(Numbers) + InLineToo(Numbers) + Taken(Numbers),
                    2 => Box<int>.InLine(Numbers) + Box<int>.PassedOn(Numbers) + Box<string>.InLine(strings) + Box<int>.InLine(Numbers) + Box<string>.PassedOn(strings),
                    3 => ReferenceEquals(Box<int>.Pick(), Box<int>.Pick()) + Box<string>.InLine(strings) + ReferenceEquals(Box<string>.Pick(), Box<string>.Pick()),
                    // Method groups.
                    4 => Groups(Numbers) + GroupTaken(Numbers) + Groups(Numbers),
                    // A cache of the program's own, which it tests for null.
                    5 => OwnCache(Numbers) + (own is null) + OwnCache(Numbers),
                    6 => SecondCache(Numbers, false) + (second is null) + SecondCache(Numbers, true) + (second is null),
                    7 => Early.First + "," + Early.Second + "," + Early.Taken(3) + log,
                    8 => InLoops(Numbers, 3),
                    9 => Throwing(Numbers),
                    10 => InLine([]) + InLine([20]) + Groups([]) + Groups([3]),
                    11 => Chain(Numbers),
                    12 => Several(Numbers) + Several([1]),
                    13 => Branches(Numbers, true) + Branches(Numbers, false) + Branches([], true),
                    14 => string.Join(",", Deferred(Numbers).Select(static x => x + 1)) + string.Join(",", Deferred([])),
                    _ => InFinally(Numbers) + log,
                };
                var hash = 17;
                foreach (var c in text) hash = hash * 31 + c;
                return hash;
            }

            private static Func<int, bool> Pick() => static x => x > 6;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InLine(List<int> list)
            {
                var sum = 0;
                foreach (var x in list.Where(Pick())) sum += x;
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedOn(List<int> list) => string.Join(",", Kept(Pick(), list)) + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static List<T> Kept<T>(Func<T, bool> keep, List<T> list) => list.FindAll(new Predicate<T>(keep));

            private static Func<int, bool> PickToo() => static x => x % 2 == 0;

            // The query and the delegate in one method.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Taken(List<int> list)
            {
                var sum = 0;
                foreach (var x in list.Where(PickToo())) sum += x;
                return sum + "," + Kept(PickToo(), list).Count + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InLineToo(List<int> list)
            {
                var sum = 0;
                foreach (var x in list.Where(PickToo())) sum -= x;
                return sum + ";";
            }

            private static bool IsOdd(int x) => (x & 1) != 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Groups(List<int> list)
            {
                var sum = 0;
                foreach (var x in list.Where(IsOdd)) sum += x;
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string GroupTaken(List<int> list) => Kept(IsOdd, list).Count + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OwnCache(List<int> list)
            {
                var before = own is null;
                var sum = 0;
                foreach (var x in list.Where(own ??= new Func<int, bool>(IsOdd))) sum += x;
                return before + "," + sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SecondCache(List<int> list, bool uses)
            {
                var sum = 0;
                if (uses)
                {
                    foreach (var x in list.Where(second ??= IsOdd)) sum += x;
                }
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InLoops(List<int> list, int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++)
                {
                    foreach (var x in list.Where(static x => x > 8).Select(static x => x * 3)) sum += x + i;
                }
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throwing(List<int> list)
            {
                var sum = 0;
                try
                {
                    foreach (var x in list.Where(static x => x == 18 ? throw new InvalidOperationException("at 18") : x > 6)) sum += x;
                }
                catch (InvalidOperationException exception)
                {
                    return sum + exception.Message + ";";
                }
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Chain(List<int> list)
            {
                var sum = 0L;
                foreach (var x in list.Where(static x => x > 2).Select(static x => (long)x * x).Where(static x => x % 2 != 0)) sum += x;
                return sum + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Several(List<int> list) =>
                list.Where(static x => x > 6).Sum() + "," + list.Any(static x => x > 100) + "," + list.Count(static x => x > 1) + "," +
                list.Select(static x => -x).Max() + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Branches(List<int> list, bool high)
            {
                var sum = 0;
                foreach (var x in high ? list.Where(static x => x > 9) : list.Where(static x => x < 9)) sum += x;
                foreach (var x in list.Where(high ? static x => x > 7 : static x => x < 7)) sum += 1000 * x;
                return sum + ";";
            }

            // An iterator keeps its delegate from one step to the next.
            private static IEnumerable<int> Deferred(List<int> list)
            {
                foreach (var x in list.Where(static x => x > 6)) yield return x;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InFinally(List<int> list)
            {
                var sum = 0;
                try
                {
                    Mark("body");
                }
                finally
                {
                    foreach (var x in list.Where(static x => x > 11)) sum += x;
                    Mark("finally" + sum);
                }
                return sum + ";";
            }
        }
        """;
}

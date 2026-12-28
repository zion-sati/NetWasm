// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

using static CompilerTestSupport;

// Loops that start from the first element, against desktop .NET: the enumerator's MoveNext is called once ahead of the
// loop, by hand over each collection with an enumerator that is a struct and by the queries that do so (Max, Min, MinBy,
// MaxBy and Aggregate). The collections are empty, have one element and many, and change under the loop; the loop breaks,
// throws, runs inside another one and is followed by a second one over the same enumerator, and Current is read before the
// first element and after the last. Every step is logged.
public sealed class FirstElementCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsThatStartFromTheFirstElementMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("FirstElement", "NetWasm.Correctness.FirstElement", Source, [.. Enumerable.Range(0, Shapes * 5)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    // The enumerator's two calls of MoveNext are inlined together, or, where another call keeps it in memory, neither the
    // one outside the loop nor, under the loops policy, the one in it.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void AMoveNextAheadOfTheLoopInlinesWithTheLoops(FinalWasmOptimization optimization, bool keepsBoth)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"FirstElement_{optimization}", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [.. assets.Framework], "NetWasm.Correctness.FirstElement.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization));

        int Calls(string caller) => Assert.Single(compilation.Program.Methods.Values, method =>
                method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == caller).Body.Instructions
            .Count(static instruction => instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "MoveNext" });

        Assert.All(["MostOfList", "MostOfSet", "MostOfMap", "MostOfKeys", "MostOfQueue", "InALoop", "InTwoLoops"], caller => Assert.Equal(0, Calls(caller)));
        Assert.Equal(keepsBoth ? 2 : 1, Calls("PassedOn"));
    }

    private const int Shapes = 24;

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.FirstElement;

        public sealed class RefusedException(string message) : Exception(message);

        public sealed class Item(int id, int price)
        {
            public int Id = id;
            public int Price = price;
        }

        public static class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = "";
                int[] numbers = (input % 5) switch
                {
                    0 => [],
                    1 => [4],
                    2 => [3, -9, 12, 12, 5, 7],
                    3 => [int.MinValue, int.MaxValue, 0],
                    _ => [.. Enumerable.Range(0, 40).Select(static number => number * 37 % 41 - 20)],
                };
                string text;
                try
                {
                    text = Shape(input / 5, numbers);
                }
                catch (Exception exception)
                {
                    // Not the type's name, which a program here has no file of names to read from.
                    text = exception switch
                    {
                        RefusedException => "refused " + exception.Message,
                        InvalidOperationException => "invalid operation",
                        ArgumentNullException => "null argument",
                        DivideByZeroException => "divided",
                        _ => "other",
                    };
                }
                var hash = 17;
                foreach (var character in s_log + "=" + text) hash = unchecked(hash * 31 + character);
                return hash;
            }

            private static void Log(string text) => s_log += text + ";";

            private static List<Item> Items(int[] numbers) => [.. numbers.Select(static (number, index) => new Item(index, number))];

            private static string Shape(int shape, int[] numbers) => shape switch
            {
                0 => "" + MostOfList([.. numbers]),
                1 => "" + MostOfSet([.. numbers]),
                2 => "" + MostOfMap(numbers.Distinct().ToDictionary(static number => number, static number => number ^ 5)),
                3 => "" + MostOfKeys(numbers.Distinct().ToDictionary(static number => number, static number => number ^ 5)),
                4 => "" + MostOfQueue(new Queue<int>(numbers)),
                5 => InALoop([.. numbers]),
                6 => InTwoLoops([.. numbers]),
                7 => "" + PassedOn([.. numbers]),
                8 => "" + NoLoop([.. numbers]),
                9 => Changed([.. numbers]),
                10 => Stopped([.. numbers]),
                11 => Outside([.. numbers]),
                12 => Guarded([.. numbers]),
                13 => Removed([.. numbers]),
                14 => "" + Items(numbers).Max(static item => item.Price),
                15 => "" + Items(numbers).Min(static item => { Log("" + item.Id); return item.Price; }),
                16 => "" + Items(numbers).MinBy(static item => item.Price)?.Id,
                17 => "" + Items(numbers).MaxBy(static item => { Log("" + item.Id); return item.Price; })?.Id,
                18 => "" + new List<int>(numbers).Aggregate(static (all, number) => unchecked(all * 3 + number)),
                19 => "" + new HashSet<int>(numbers).Max(static number => number ^ 3),
                20 => "" + ChangedByTheLambda([.. numbers]),
                21 => "" + new List<int>(numbers).Max(static number => number == 12 ? throw new RefusedException("lambda") : (long)number),
                22 => "" + ((List<int>)null).Max(static number => number + 1),
                _ => "" + new List<int>(numbers).Max(static number => number * 0.5) + new List<int>(numbers).Min(static number => (int?)number),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MostOfList(List<int> numbers)
            {
                var each = numbers.GetEnumerator();
                if (!each.MoveNext()) return -1;
                var most = each.Current;
                while (each.MoveNext()) if (each.Current > most) most = each.Current;
                return most;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MostOfSet(HashSet<int> numbers)
            {
                var each = numbers.GetEnumerator();
                if (!each.MoveNext()) return -1;
                var most = each.Current;
                while (each.MoveNext()) if (each.Current > most) most = each.Current;
                return most;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MostOfMap(Dictionary<int, int> map)
            {
                var each = map.GetEnumerator();
                if (!each.MoveNext()) return -1;
                var most = each.Current.Value;
                while (each.MoveNext()) if (each.Current.Value > most) most = each.Current.Value + each.Current.Key;
                return most;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MostOfKeys(Dictionary<int, int> map)
            {
                var each = map.Keys.GetEnumerator();
                if (!each.MoveNext()) return -1;
                var most = each.Current;
                while (each.MoveNext()) if (each.Current > most) most = each.Current;
                return most;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MostOfQueue(Queue<int> numbers)
            {
                var each = numbers.GetEnumerator();
                if (!each.MoveNext()) return -1;
                var most = each.Current;
                while (each.MoveNext()) if (each.Current > most) most = each.Current;
                return most;
            }

            // The enumerator starts anew each time round the outer loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop(List<int> numbers)
            {
                long sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    var each = numbers.GetEnumerator();
                    if (!each.MoveNext()) continue;
                    long first = each.Current;
                    while (each.MoveNext()) sum += each.Current - first * round;
                    sum = sum * 7 + first;
                }
                return sum + "";
            }

            // The second loop goes on where the first one stopped.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InTwoLoops(List<int> numbers)
            {
                var each = numbers.GetEnumerator();
                if (!each.MoveNext()) return "none";
                long sum = each.Current, rest = 0;
                while (each.MoveNext() && each.Current != 12) sum += each.Current;
                while (each.MoveNext()) rest = rest * 3 + each.Current;
                return sum + "," + rest;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PassedOn(List<int> numbers)
            {
                var each = numbers.GetEnumerator();
                if (!each.MoveNext()) return -1;
                var sum = Skip(ref each);
                while (each.MoveNext()) sum = sum * 3 + each.Current;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Skip(ref List<int>.Enumerator each) => each.MoveNext() ? each.Current : -7;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NoLoop(List<int> numbers)
            {
                var each = numbers.GetEnumerator();
                return each.MoveNext() ? each.Current : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(List<int> numbers)
            {
                var each = numbers.GetEnumerator();
                if (!each.MoveNext()) return "none";
                long sum = each.Current;
                while (each.MoveNext())
                {
                    Log("got " + each.Current);
                    if (each.Current == 5) numbers.Add(1);
                    sum += each.Current;
                }
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Stopped(List<int> numbers)
            {
                var each = numbers.GetEnumerator();
                if (!each.MoveNext()) throw new RefusedException("none");
                long sum = each.Current;
                while (each.MoveNext())
                {
                    if (each.Current == int.MaxValue) break;
                    if (each.Current == 5) throw new RefusedException("after " + sum);
                    sum += each.Current;
                }
                return sum + " at " + each.Current;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Outside(List<int> numbers)
            {
                var each = numbers.GetEnumerator();
                var text = each.Current + ":";
                if (each.MoveNext()) text += each.Current;
                while (each.MoveNext()) text += "," + each.Current;
                return text + ":" + each.Current + ":" + each.MoveNext() + ":" + each.Current;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Guarded(HashSet<int> numbers)
            {
                long sum = 0;
                using (var each = numbers.GetEnumerator())
                {
                    try
                    {
                        if (!each.MoveNext()) return "none";
                        sum = 100 / (each.Current - 3);
                        while (each.MoveNext()) sum += 100 / (each.Current - 5);
                    }
                    catch (DivideByZeroException)
                    {
                        Log("divided at " + each.Current);
                    }
                    finally
                    {
                        Log("left");
                    }
                }
                return sum + "";
            }

            // Removing the element the loop is at does not end a dictionary's enumeration.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Removed(List<int> numbers)
            {
                var map = new Dictionary<int, int>();
                foreach (var number in numbers) map[number] = number + 1;
                var each = map.GetEnumerator();
                if (!each.MoveNext()) return "none";
                map.Remove(each.Current.Key);
                long sum = each.Current.Value;
                while (each.MoveNext())
                {
                    if ((each.Current.Key & 1) == 0) map.Remove(each.Current.Key);
                    sum = sum * 3 + each.Current.Value;
                }
                return sum + "," + map.Count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ChangedByTheLambda(List<int> numbers) => numbers.Max(number =>
            {
                Log("" + number);
                if (number == 7) numbers.Add(1);
                return number;
            });
        }
        """;
}

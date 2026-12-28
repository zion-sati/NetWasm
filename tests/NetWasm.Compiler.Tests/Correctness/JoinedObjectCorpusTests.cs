// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

using static CompilerTestSupport;

// Objects of one class that several paths make and leave in the same place, against desktop .NET: the iterators of Skip and
// Take, whose Take gives itself or a new one, over lists and other collections, with counts below zero, past the end and at
// the largest, queries read twice, and objects of the program's own that are made on one path, on each, or in a loop beside
// an older one, written and read through a reference, in handlers and filters. Every element read and every call of a lambda
// is logged.
public sealed class JoinedObjectCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ObjectsThatMeetMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("JoinedObject", "NetWasm.Correctness.JoinedObject", Source, [.. Enumerable.Range(0, Shapes)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    // The iterators of a page of a list are gone, whether its counts are known or not.
    [Fact]
    public void APageOfAListMakesNoIterator() =>
        AssertNoIterator(FinalWasmOptimization.O3, "Page", "KnownPage", "SelectedPage", "PageOrRest");

    // The second reading takes a copy of the query's iterator, or the iterator itself.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AQueryReadTwiceMakesNoIterator(FinalWasmOptimization optimization) =>
        AssertNoIterator(optimization, "FilterReadTwice", "SelectReadTwice");

    private static void AssertNoIterator(FinalWasmOptimization optimization, params string[] names)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("JoinedObject", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [.. assets.Framework], "NetWasm.Correctness.JoinedObject.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization)
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

        // A copy that knows its list's class is among the constructed methods.
        var methods = compilation.Program.Methods.Values.Concat(compilation.Program.ConstructedMethods.Values).ToLookup(static method => method.Method.Definition.Name);

        Assert.All(names, name =>
        {
            Assert.NotEmpty(methods[name]);
            Assert.All(methods[name], static method => Assert.DoesNotContain(method.Body.Instructions,
                static instruction => instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value.DeclaringType: var made } } &&
                    made.CanonicalName.Contains("Iterator", StringComparison.Ordinal)));
        });
    }

    private const int Shapes = 38;

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.JoinedObject;

        public sealed class RefusedException(string message) : Exception(message);

        // Logs what is read of it.
        public sealed class Watched(int count) : IList<int>
        {
            public int Count { get { EntryPoint.Log("count"); return count; } }
            public bool IsReadOnly => true;
            public int this[int index] { get { EntryPoint.Log("at" + index); return index * 7; } set => throw new NotSupportedException(); }
            public IEnumerator<int> GetEnumerator() { for (var index = 0; index < count; index++) yield return index * 7; }
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public int IndexOf(int item) => throw new NotSupportedException();
            public bool Contains(int item) => throw new NotSupportedException();
            public void CopyTo(int[] array, int start) { EntryPoint.Log("copy"); for (var index = 0; index < count; index++) array[start + index] = index * 7; }
            public void Insert(int index, int item) => throw new NotSupportedException();
            public void RemoveAt(int index) => throw new NotSupportedException();
            public void Add(int item) => throw new NotSupportedException();
            public void Clear() => throw new NotSupportedException();
            public bool Remove(int item) => throw new NotSupportedException();
        }

        public sealed class Pair(int one, int two)
        {
            public int One = one;
            public int Two = two;
            public int Sum() => One * 31 + Two;
        }

        public sealed class Mark
        {
            public int One, Two;
            public string Text;
            public Mark(int one, int two) { One = one; Two = two; }
            public Mark(string text) { Text = text; }
            public int Sum() => unchecked(One * 31 + Two + (Text == null ? 0 : Text.Length * 1000));
        }

        public sealed class Numbers(int first, int last) : IEnumerable<int>
        {
            public IEnumerator<int> GetEnumerator() { for (var number = first; number < last; number++) yield return number; }
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public static class EntryPoint
        {
            private static readonly int[] s_counts = [-3, 0, 1, 3, 7, 45, int.MaxValue];
            private static readonly int[] s_sizes = [0, 1, 6, 40];
            private static int s_hash;

            public static int Trace() => 0;

            public static int Run(int shape)
            {
                s_hash = 17;
                foreach (var size in s_sizes)
                {
                    foreach (var skipped in s_counts)
                    {
                        foreach (var taken in s_counts)
                        {
                            try
                            {
                                Log(Shape(shape, [.. Enumerable.Range(0, size).Select(static number => number * 37 % 41 - 20)], skipped, taken));
                            }
                            catch (RefusedException exception)
                            {
                                Log("refused " + exception.Message);
                            }
                            catch (ArgumentNullException exception)
                            {
                                Log("null " + exception.ParamName);
                            }
                        }
                    }
                }

                return s_hash;
            }

            public static void Log(string text)
            {
                foreach (var character in text) s_hash = unchecked(s_hash * 31 + character);
                s_hash = unchecked(s_hash * 31 + ';');
            }

            private static string Shape(int shape, List<int> list, int skipped, int taken) => shape switch
            {
                0 => Page(list, skipped, taken),
                1 => KnownPage(list),
                2 => SelectedPage(list, skipped, taken),
                3 => PageOrRest(list, skipped, taken),
                4 => All(list.Take(taken).Skip(skipped)),
                5 => All(list.Skip(skipped).Skip(taken)) + All(list.Take(skipped).Take(taken)),
                6 => All(list.Skip(skipped).Take(taken).Take(3).Skip(1)),
                7 => string.Join(",", list.Skip(skipped).Take(taken).ToList()) + "," + list.Skip(skipped).Take(taken).ToArray().Length,
                8 => All(list.Where(static number => { Log("w" + number); return number > -10; }).Skip(skipped).Take(taken)),
                9 => All(list.ToArray().Skip(skipped).Take(taken)) + All(new HashSet<int>(list).Skip(skipped).Take(taken)),
                10 => All(new Watched(list.Count).Skip(skipped).Take(taken)),
                11 => Changed(list, skipped, taken),
                12 => list.Skip(skipped).Take(taken).Count() + "," + list.Skip(skipped).Take(taken).FirstOrDefault(-99) + "," + list.Skip(skipped).Take(taken).LastOrDefault(-98),
                13 => Refusing(list, skipped, taken),
                14 => Either(list.Count > 1, skipped, taken),
                15 => MaybeFiltered(list, taken > 2),
                16 => MadeOnEachPath(skipped, taken),
                17 => BesideAnOlderOne(list.Count, skipped),
                18 => InAHandler(list, skipped),
                19 => TwoAtOnce(skipped, taken),
                20 => MadeInALoop(list),
                21 => FilterReadTwice(list) + FilterReadTwice([.. list.Skip(skipped)]),
                22 => SelectReadTwice(list) + SelectReadTwice([.. list.Take(taken)]),
                23 => TakeAfterWhere(list, taken),
                24 => ArmsOfASwitch(unchecked(skipped + list.Count) % 8, taken & 7),
                25 => NestedJoins(unchecked(skipped + list.Count) % 8, taken & 7),
                26 => OlderWrittenAcrossANewOne(skipped & 7, taken & 7),
                27 => OlderReadBesideANewOne(skipped & 7, taken & 7),
                28 => ReferenceIntoAField(unchecked(skipped + list.Count) % 8, taken & 7),
                29 => KeptFromEarlierRounds(list.Count + (skipped & 7)),
                30 => Filtered(list, skipped),
                31 => FinallyWithContinueAndBreak(list, skipped),
                32 => NullOnOnePath(skipped),
                33 => Swapped(list.Count + (skipped & 7)),
                34 => PageInAPage(list, skipped, taken),
                35 => PageOf(list.ConvertAll(static number => "t" + number), skipped, taken),
                36 => PageOf(list.ConvertAll(static number => number * 5000000000L), skipped, taken),
                _ => Page(list.Count == 1 ? null : list, skipped, taken),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilterReadTwice(List<int> list)
            {
                var query = list.Where(static number => { Log("c" + number); return (number & 1) != 0; });
                long sum = query.Count();
                foreach (var number in query) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SelectReadTwice(List<int> list)
            {
                var query = list.Select(static number => { Log("d" + number); return number * 3; });
                long sum = query.Count();
                foreach (var number in query) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TakeAfterWhere(List<int> list, int taken)
            {
                long sum = 0;
                foreach (var number in list.Where(static number => { Log("e" + number); return (number & 1) != 0; }).Take(taken)) sum = sum * 3 + number;
                return sum + "";
            }

            private static string All(IEnumerable<int> numbers)
            {
                var text = "";
                foreach (var number in numbers) text += number + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Page(List<int> list, int skipped, int taken)
            {
                long sum = 0;
                foreach (var number in list.Skip(skipped).Take(taken)) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string KnownPage(List<int> list)
            {
                long sum = 0;
                foreach (var number in list.Skip(2).Take(5)) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SelectedPage(List<int> list, int page, int size)
            {
                long sum = 0;
                foreach (var number in list.Skip(unchecked(page * size)).Take(size).Select(static number => { Log("s" + number); return number * 2L; })) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PageOrRest(List<int> list, int skipped, int taken)
            {
                var query = list.Skip(skipped);
                if (taken >= 0) query = query.Take(taken);
                long sum = 0;
                foreach (var number in query) sum = sum * 3 + number;
                return sum + "";
            }

            // The list grows and shrinks under the loop, which reads it by index.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(List<int> list, int skipped, int taken)
            {
                long sum = 0;
                foreach (var number in list.Skip(skipped).Take(taken))
                {
                    sum = sum * 3 + number;
                    if (number == 17) list.RemoveRange(list.Count / 2, list.Count - list.Count / 2);
                    else if (list.Count < 50 && (number & 3) == 0) list.Add(number);
                }

                return sum + "," + list.Count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Refusing(List<int> list, int skipped, int taken)
            {
                long sum = 0;
                try
                {
                    foreach (var number in list.Skip(skipped).Take(taken).Select(static number => number == 17 ? throw new RefusedException("17") : number)) sum = sum * 3 + number;
                }
                finally
                {
                    Log("sum " + sum);
                }

                return "all";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Either(bool first, int one, int two)
            {
                IEnumerable<int> numbers = first ? new Numbers(Math.Min(one, 40), 47) : new Numbers(-4, Math.Min(two, 9));
                long sum = 0;
                foreach (var number in numbers) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MaybeFiltered(List<int> list, bool even)
            {
                var query = list.Where(static number => { Log("a" + number); return number > -10; });
                if (even) query = query.Where(static number => { Log("b" + number); return (number & 1) == 0; });
                long sum = 0;
                foreach (var number in query) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeOnEachPath(int one, int two)
            {
                var pair = one < two ? new Pair(one, two) : one == two ? new Pair(1, 1) : new Pair(two, one);
                pair.One ^= 5;
                return pair.Sum() + "," + pair.Two;
            }

            // The older object is read after a newer one was made on one of the paths.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BesideAnOlderOne(int count, int start)
            {
                var older = new Pair(start & 0xff, 1);
                var sum = 0;
                for (var index = 0; index < count; index++)
                {
                    var one = (index & 1) == 0 ? older : new Pair(index, 2);
                    one.One += index;
                    sum = unchecked(sum * 7 + older.Sum() + one.Sum());
                }

                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InAHandler(List<int> list, int index)
            {
                var pair = new Pair(1, index);
                try
                {
                    if (list.Count > 5) pair = new Pair(2, index);
                    pair.Two = list[index];
                    if (pair.Two > 3) pair = new Pair(3, index);
                    pair.One += list[pair.Two & 7];
                }
                catch (ArgumentOutOfRangeException)
                {
                    pair.One += 100;
                }

                return pair.Sum() + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoAtOnce(int one, int two)
            {
                var low = one < two ? new Pair(one, 1) : new Pair(two, 2);
                var high = one < two ? new Pair(two, 3) : new Pair(one, 4);
                return unchecked(low.Sum() * 7 + high.Sum()) + "," + ReferenceEquals(low, high);
            }

            // Each round leaves the next one the object it made last, or the one it was given.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeInALoop(List<int> list)
            {
                var last = new Pair(0, 0);
                foreach (var number in list)
                {
                    if ((number & 1) == 0) last = new Pair(last.Two, number);
                    else last.One += number;
                }

                return last.One + "," + last.Two;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ArmsOfASwitch(int arm, int value)
            {
                var mark = arm switch
                {
                    0 => new Mark(value, 1),
                    1 => new Mark("ab" + value),
                    2 => new Mark(2, value),
                    5 => new Mark(value, value),
                    _ => new Mark(9, 9),
                };
                mark.One += arm;
                return mark.Sum() + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NestedJoins(int one, int two)
            {
                var mark = one > 2 ? two > 1 ? new Mark(two, 1) : new Mark("x") : two > 1 ? new Mark(3, two) : new Mark(4, 4);
                var other = mark;
                if (one == 3) other = new Mark(mark.Two, mark.One);
                return other.Sum() + "";
            }

            // The older object is on the stack while the newer one is made.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OlderWrittenAcrossANewOne(int one, int two)
            {
                var mark = one > 2 ? new Mark(two, 1) : new Mark(1, two);
                mark.One = new Mark(mark.Two, 7).Sum() + mark.Two;
                return mark.Sum() + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OlderReadBesideANewOne(int one, int two)
            {
                var mark = new Mark(two, 1);
                var older = mark;
                if (one > 2) mark = new Mark(one, 5);
                return older.Sum() + "," + mark.Sum() + "," + ReferenceEquals(older, mark);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReferenceIntoAField(int one, int two)
            {
                var mark = one > 2 ? new Mark(two, 1) : new Mark(1, two);
                ref var field = ref mark.One;
                field += 5;
                if (one == 4) mark = new Mark(0, 0);
                field *= 3;
                return mark.Sum() + "," + field;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string KeptFromEarlierRounds(int count)
            {
                Mark last = null, third = null;
                var sum = 0;
                for (var index = 0; index < count; index++)
                {
                    var mark = (index & 1) == 0 ? new Mark(index, 1) : new Mark("t" + index);
                    if (last != null) sum = unchecked(sum * 3 + last.Sum());
                    if (index % 3 == 0) third = mark;
                    last = mark;
                    if (third != null) sum = unchecked(sum + third.One);
                }

                return sum + "";
            }

            // The filter reads the object that was there when the read failed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Filtered(List<int> list, int index)
            {
                var mark = new Mark(1, index);
                try
                {
                    if (index > 1) mark = new Mark("f" + index);
                    mark.One = list[index];
                    mark = new Mark(mark.One, 8);
                    mark.Two = list[index + 1];
                }
                catch (ArgumentOutOfRangeException) when (mark.Sum() > 40)
                {
                    return "filtered " + mark.Sum();
                }
                catch (ArgumentOutOfRangeException)
                {
                    mark.One += 50;
                }
                finally
                {
                    mark.Two += 3;
                    Log("finally " + mark.Sum());
                }

                return mark.Sum() + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FinallyWithContinueAndBreak(List<int> list, int index)
            {
                var mark = new Mark(1, index);
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    try
                    {
                        mark = (round & 1) == 0 ? new Mark(round, index) : new Mark("g");
                        if (index == round) continue;
                        sum = unchecked(sum + list[index]);
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        sum = unchecked(sum + mark.Sum());
                        break;
                    }
                    finally
                    {
                        sum = unchecked(sum * 5 + mark.Sum());
                    }
                }

                return unchecked(sum + mark.Sum()) + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NullOnOnePath(int one)
            {
                Mark mark = null;
                if (one > 1) mark = new Mark(one, 1);
                else if (one == 1) mark = new Mark("n");
                try
                {
                    return mark.Sum() + "";
                }
                catch (NullReferenceException)
                {
                    return "none";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Swapped(int count)
            {
                var one = new Mark(1, 2);
                var two = new Mark(3, 4);
                for (var index = 0; index < count; index++)
                {
                    var before = one;
                    one = two;
                    two = (index & 1) == 0 ? before : new Mark(index, before.One);
                    one.One++;
                }

                return one.Sum() + "," + two.Sum();
            }

            // The page is read again while a loop reads it, after a collection.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PageInAPage(List<int> list, int skipped, int taken)
            {
                var query = list.Skip(skipped).Take(taken);
                long sum = 0;
                foreach (var number in query)
                {
                    sum = unchecked(sum * 3 + number);
                    if ((number & 7) == 0) GC.Collect();
                    foreach (var inner in query.Skip(1).Take(2)) sum = unchecked(sum * 5 + inner);
                }

                return sum + "," + query.Count();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PageOf<T>(List<T> list, int skipped, int taken)
            {
                var text = "";
                foreach (var item in list.Skip(skipped).Take(taken)) text += item + ";";
                return text;
            }
        }
        """;
}

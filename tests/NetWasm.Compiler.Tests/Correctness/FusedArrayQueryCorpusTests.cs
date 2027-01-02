// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Queries over arrays, against desktop .NET. LINQ answers an empty array with an object of another class, so the query's
// own object meets that one before it is used, and the compiler gives each a path of its own (ObjectPathSplitter). The
// levels are named, as None and O0 fuse nothing.
public sealed class FusedArrayQueryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FusedQueriesOverArraysMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("FusedArrayQueries", "NetWasm.Correctness.FusedArrayQueries", Source, [.. Enumerable.Range(0, 42)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.FusedArrayQueries;

        public static class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                string text;
                s_log = "";
                try
                {
                    text = input switch
                    {
                        0 => FilteredSum(Numbers(20)).ToString() + "," + FilteredSum(Numbers(1)).ToString(),
                        1 => FilteredSum([]).ToString() + CapturedSum([], 3).ToString() + "|" + Listed([]) + ListedNames([]) + Projected([]) + Both([], "p"),
                        2 => CapturedSum(Numbers(20), 3).ToString() + "," + CapturedSum(Numbers(20), 100).ToString(),
                        3 => Listed(Numbers(12)),
                        4 => ListedNames(Names(9)),
                        5 => Projected(Names(6)),
                        6 => Both(Names(5), "p"),
                        7 => OnlyTheQueryHoldsItsSource(7) + "|" + OnlyTheQueryHoldsItsSource(0),
                        8 => LeftEarly(Numbers(12)),
                        9 => LambdaThrows(Numbers(8)) + "|" + LambdaThrows(Numbers(2)),
                        10 => Overflows([int.MaxValue, 0, 1]) + Overflows([int.MaxValue, 0]) + s_log,
                        11 => NoSource(null) + NoSource([4]),
                        12 => SourceChanges(Numbers(6)),
                        13 => QueriedAgain(Numbers(6)),
                        14 => Nested(Names(4)),
                        15 => Covariant(Names(3)) + Covariant([1, "two", null, 3L]),
                        16 => AnySource(Numbers(9)).ToString() + "," + AnySource(new List<int>(Numbers(7))).ToString() + "," +
                            AnySource(new HashSet<int>(Numbers(5))).ToString(),
                        17 => InALoop(),
                        18 => ChainSum(Numbers(20), 3).ToString() + "," + ChainSum([], 3).ToString() + "," + ChainSum([1], 3).ToString(),
                        19 => ChainText(Names(9)) + "|" + ChainText([]) + "|" + ChainText(["n1"]),
                        20 => ChainInALoop(),
                        21 => ChainThrows(Numbers(9)) + ChainThrows([]) + s_log,
                        22 => Filled(Numbers(9)) + Filled([]) + Filled([3]),
                        23 => FilledFromCaptured(Numbers(9), 5) + FilledFromCaptured([], 5),
                        24 => FilledByAMethod(Numbers(9)),
                        25 => FilledByAStructsMethod(Numbers(5)),
                        26 => FilledByAnExtension(Names(4), "p"),
                        27 => FilledByAnOverride(Numbers(4), new Doubler()) + FilledByAnOverride(Numbers(4), new Tripler()),
                        28 => FillThrows([4, 2, 0, 1]) + FillThrows([4, 2]) + s_log + NoSelector([1], null) + NoSelector([1], static number => number),
                        29 => TakenBeforeTheLoop(Numbers(12)) + TakenBeforeTheLoop([]) + TakenBeforeTheLoop([3, 8]),
                        30 => InAHandler(Numbers(12)) + InAHandler([6, 9]),
                        31 => EveryLength(),
                        32 => PastTheEnd(Numbers(9)) + PastTheEnd(Numbers(40)) + PastTheEnd([]),
                        34 => CheckedCondition(Numbers(40)) + Caught(static () => CheckedCondition(With(Numbers(40), 33, int.MaxValue / 2))) + CheckedCondition([]),
                        35 => CheckedValue(Numbers(40), 5) + Caught(static () => CheckedValue(With(Numbers(40), 33, int.MaxValue / 2), 5)) +
                            Caught(static () => CheckedValue(With(Numbers(40), 34, int.MaxValue / 3), 5)) + CheckedValue(With(Numbers(40), 34, int.MaxValue / 3), -9),
                        36 => CheckedCount(Numbers(40), 0) + Caught(static () => CheckedCount(Numbers(40), int.MaxValue - 11)) + CheckedCount([], int.MaxValue),
                        37 => EachSecond(static (source, other) => AgainstAnArray(source, other)),
                        38 => EachSecond(static (source, other) => AgainstMemory(source, other)),
                        39 => EachSecond(static (source, other) => ThroughATable(source, other)),
                        40 => EachSecond(static (source, other) => IndexedAgainstAnArray(source, other)),
                        41 => EachSecond(static (source, other) => IndexedAgainstASpan(source, other)),
                        _ => CountedPastTheLargest(int.MaxValue - 20, 41) + CountedPastTheLargest(-3, 30) + CountedPastTheLargest(5, 0),
                    };
                }
                catch (Exception exception)
                {
                    text = "threw " + exception.Message;
                }
                var sum = text.Length;
                foreach (var letter in text) sum = unchecked(sum * 31 + letter);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Numbers(int count)
            {
                var numbers = new int[count];
                for (var index = 0; index < count; index++) numbers[index] = index * 7 % 11 - 2;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string[] Names(int count)
            {
                var names = new string[count];
                for (var index = 0; index < count; index++) names[index] = "n" + index.ToString();
                return names;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FilteredSum(int[] source) => source.Where(static number => number > 1).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CapturedSum(int[] source, int least) => source.Where(number => number >= least).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Listed(int[] source)
            {
                var text = "";
                foreach (var number in source.Where(static number => number % 2 != 0)) text += number.ToString() + ";";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ListedNames(string[] source)
            {
                var text = "";
                foreach (var name in source.Where(static name => (name + "x")[1] % 2 == 0)) text += name + ";";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Projected(string[] source)
            {
                var text = "";
                foreach (var name in source.Select(static name => name + name.Length.ToString())) text += name + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Both(string[] source, string prefix)
            {
                var text = "";
                foreach (var name in source.Where(static name => name != "n2").Select(name => prefix + name)) text += name + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ChainSum(int[] source, int factor) => source.Where(static number => number > 1).Select(number => number * factor).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChainText(string[] source)
            {
                var text = "";
                foreach (var name in source.Where(static name => name != "n1").Select(static name => name + "!").Where(static name => name != "n4!"))
                    text += name + ",";
                return text;
            }

            // What the chain leaves in its locals must not reach the next turn, whose array may be empty.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChainInALoop()
            {
                var text = "";
                for (var count = 0; count < 6; count++)
                {
                    var names = Names(count % 3);
                    text += names.Where(name => name != "n" + count.ToString()).Select(name => name.Length + count).Sum().ToString() + ",";
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChainThrows(int[] source)
            {
                try
                {
                    return source.Where(static number => number != 0).Select(static number => 100 / (number - 1)).Sum().ToString();
                }
                catch (DivideByZeroException)
                {
                    s_log += "divided;";
                    return "zero";
                }
            }

            // ToArray hands the lambda to a method that fills the array: one that reads nothing of its own, one that reads what
            // it captured, and below the methods of an object, of a struct in its box, of a string and of a class overriding it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Filled(int[] source) =>
                string.Join(",", source.Select(static number => number * 2 + 1).ToArray()) + "|" +
                string.Join(",", new List<int>(source).Select(static number => number * 3L).ToArray()) + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilledFromCaptured(int[] source, int added)
            {
                var filled = new List<int>(source).Select(number => number + added).ToArray();
                added = 100;
                return string.Join(",", filled) + "|" + string.Join(",", source.Select(number => number + added).ToArray()) + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilledByAMethod(int[] source)
            {
                var counter = new Counter();
                var filled = new List<int>(source).Select(counter.Next).ToArray();
                return string.Join(",", filled) + "=" + counter.Total.ToString() + "|" + string.Join(",", source.Select(counter.Ignoring).ToArray());
            }

            // The delegate holds a box of the struct, which its method writes from one call to the next.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilledByAStructsMethod(int[] source)
            {
                var tally = new Tally { Total = 10 };
                Func<int, int> next = tally.Next;
                return string.Join(",", new List<int>(source).Select(next).ToArray()) + "|" + string.Join(",", source.Select(next).ToArray()) + "=" +
                    tally.Total.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilledByAnExtension(string[] source, string prefix) =>
                string.Join(",", new List<string>(source).Select(prefix.With).ToArray()) + "|" + string.Join(",", source.Select(prefix.Without).ToArray());

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilledByAnOverride(int[] source, Doubler doubler) =>
                string.Join(",", new List<int>(source).Select(doubler.Of).ToArray()) + "|";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FillThrows(int[] source)
            {
                try
                {
                    return string.Join(",", new List<int>(source).Select(static number => { s_log += number.ToString(); return 8 / number; }).ToArray()) + ";";
                }
                catch (DivideByZeroException)
                {
                    return "zero;";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NoSelector(int[] source, Func<int, int> selector)
            {
                try
                {
                    return source.Select(selector).ToArray().Length.ToString();
                }
                catch (ArgumentNullException exception)
                {
                    return exception.ParamName;
                }
            }

            // Its array is a local's, so only the query holds it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OnlyTheQueryHoldsItsSource(int count)
            {
                var text = "";
                foreach (var name in Names(count).Where(static name => name.Substring(1) != "3")) text += name + ".";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LeftEarly(int[] source)
            {
                var text = "";
                foreach (var number in source.Where(static number => number > 0))
                {
                    if (number == 8) break;
                    text += number.ToString() + ",";
                }
                return text + "end";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LambdaThrows(int[] source)
            {
                var seen = 0;
                try
                {
                    return source.Where(number => ++seen < 4 ? true : throw new InvalidOperationException("at " + number.ToString())).Sum().ToString();
                }
                catch (InvalidOperationException exception)
                {
                    return exception.Message + " after " + seen.ToString();
                }
            }

            // Sum adds with overflow checked, inside its own finally.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Overflows(int[] source)
            {
                try
                {
                    return source.Where(static number => number != 0).Sum().ToString();
                }
                catch (OverflowException)
                {
                    return "overflow";
                }
                finally
                {
                    s_log += "left;";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NoSource(int[] source)
            {
                try
                {
                    return source.Where(static number => number > 0).Sum().ToString();
                }
                catch (ArgumentNullException exception)
                {
                    return exception.ParamName;
                }
            }

            // The query reads the array as it is when each element is reached.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SourceChanges(int[] source)
            {
                var text = "";
                foreach (var number in source.Where(static number => number > 0))
                {
                    text += number.ToString() + ",";
                    source[^1] = number + 100;
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string QueriedAgain(int[] source)
            {
                var query = source.Where(static number => number > 1);
                var first = query.Sum();
                source[0] = 50;
                return first.ToString() + "/" + query.Sum().ToString() + "/" + query.Count().ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(string[] source)
            {
                var text = "";
                foreach (var outer in source.Where(static name => name != "n1"))
                    foreach (var inner in source.Where(name => name != outer)) text += outer + inner + " ";
                return text;
            }

            // An array of a class's objects seen as one of its base's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Covariant(object[] source)
            {
                var text = "";
                foreach (var item in source.Where(static item => item is string)) text += item.ToString() + ".";
                return text;
            }

            // The caller knows neither the source's class nor whether it is empty.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AnySource(IEnumerable<int> source) => source.Where(static number => number > 1).Sum();

            // Each turn makes another query, over an array that is empty in some of them.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop()
            {
                var text = "";
                for (var count = 0; count < 5; count++) text += Numbers(count % 3 * 4).Where(number => number > count).Sum().ToString() + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InAHandler(int[] source)
            {
                var total = 0;
                try
                {
                    total = source.Where(static number => number < 0 ? throw new FormatException("negative") : true).Sum();
                }
                catch (FormatException exception) when (source.Where(static number => number < 0).Sum() == -2)
                {
                    total = source.Where(static number => number > 5).Sum();
                    s_log += exception.Message;
                }
                return total.ToString() + s_log;
            }

            // Loops too short for a vector, whole vectors, and what is left over, whatever is at the ends.
            private static string EveryLength()
            {
                var text = "";
                for (var length = 0; length < 41; length++)
                {
                    var source = Numbers(length);
                    text += Added(source).ToString() + ":" + LastOf(source).ToString() + ",";
                    if (length > 0) source[0] = source[length - 1] = int.MaxValue;
                    text += Added(source).ToString() + ";";
                }
                try { text += Added(null).ToString(); }
                catch (ArgumentNullException) { text += "none"; }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Added(int[] source)
            {
                var total = 0L;
                foreach (var number in source.Where(static number => (number & 1) != 0)) total += number;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LastOf(int[] source)
            {
                var last = -100;
                foreach (var number in source.Where(static number => number > 3)) last = number;
                return last;
            }

            private static int[] With(int[] source, int index, int value)
            {
                source[index] = value;
                return source;
            }

            // The condition reads a second source, which is as long, longer, too short by one, much too short, empty or missing.
            private static string EachSecond(Func<int[], int[], int> query)
            {
                var text = "";
                foreach (var length in (int[])[40, 47, 39, 5, 0, -1])
                {
                    try { text += query(Numbers(40), length < 0 ? null : Numbers(length)) + ";"; }
                    catch (IndexOutOfRangeException) { text += "past;"; }
                    catch (NullReferenceException) { text += "null;"; }
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AgainstAnArray(int[] source, int[] other)
            {
                var total = 0;
                foreach (var number in source.Where((number, at) => other[at] + 3 > number)) total += number;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AgainstMemory(int[] source, ReadOnlyMemory<int> other)
            {
                var total = 0;
                foreach (var number in source.Where((number, at) => other.Span[at] + 3 > number)) total += number;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ThroughATable(int[] source, int[] table)
            {
                var total = 0;
                foreach (var number in source.Where(number => table[number + 2] > 0)) total += number;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexedAgainstAnArray(int[] source, int[] other)
            {
                var total = 0;
                for (var at = 0; at < source.Length; at++)
                {
                    if (other[at] + 3 > source[at]) total += source[at];
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexedAgainstASpan(int[] source, ReadOnlySpan<int> other)
            {
                var total = 0;
                for (var at = 0; at < source.Length; at++)
                {
                    if (other[at] + 3 > source[at]) total += source[at];
                }
                return total;
            }

            // An overflow in the condition, in a value the loop keeps, and in a second counter. The handler is the caller's: a
            // loop in a method with one keeps its locals, and then no vectors run.
            private static string Caught(Func<string> query)
            {
                try { return query(); }
                catch (OverflowException) { return "over;"; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CheckedCondition(int[] source)
            {
                var total = 0;
                foreach (var number in source.Where(static number => checked(number * 3) > 5)) total += number;
                return total + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CheckedValue(int[] source, int added)
            {
                var (total, mixed) = (0, 0);
                foreach (var number in source.Where(static number => number > 1))
                {
                    var kept = checked(added + number * 3);
                    total += kept;
                    mixed ^= kept;
                }
                return total + " " + mixed + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CheckedCount(int[] source, int count)
            {
                var total = 0;
                foreach (var number in source.Where(static number => number > 1))
                {
                    total += number;
                    count = checked(count + 1);
                }
                return total + " " + count + ";";
            }

            // An iterator that steps out of the array: what was added up before counts.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PastTheEnd(int[] source)
            {
                var (total, count) = (0L, 0);
                try
                {
                    foreach (var number in Endless(source))
                    {
                        total += number;
                        count++;
                    }
                }
                catch (IndexOutOfRangeException)
                {
                    return total + " of " + count + ";";
                }
                return "ended;";
            }

            private static IEnumerable<int> Endless(int[] source)
            {
                for (var index = 0; ; index++)
                {
                    if (source[index] > 0) yield return source[index];
                }
            }

            // Two counters that stay as far apart while one of them wraps.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CountedPastTheLargest(int first, int count)
            {
                var (total, last) = (0L, 0);
                foreach (var number in From(first, count))
                {
                    total += number;
                    last = number;
                }
                return total + " to " + last + ";";
            }

            private static IEnumerable<int> From(int first, int count)
            {
                for (var index = first; index != unchecked(first + count); index++)
                {
                    var next = unchecked(index + 1);
                    if ((next & 3) != 0) yield return unchecked(next - 1);
                }
            }

            // Another enumerator of the query is open while the loop runs, in a try block that starts where the query is used.
            private static string TakenBeforeTheLoop(int[] source)
            {
                var limit = 4;
                var query = source.Where(number => number < limit * 3).Select(number => number + limit).Where(static number => number % 3 != 0);
                var early = query.GetEnumerator();
                var text = early.MoveNext() + ":";
                foreach (var number in query) text += number + ",";
                text += early.Current + ";";
                while (early.MoveNext()) text += early.Current + ",";
                early.Dispose();
                foreach (var number in query) text += number + ".";
                return text;
            }

            private static string With(this string prefix, string name) => prefix + name;

            private static string Without(this string prefix, string name) => name + "!";

            private sealed class Counter
            {
                public int Total;

                public int Next(int number) => Total += number;

                public int Ignoring(int number) => number + 1;
            }

            private struct Tally
            {
                public int Total;

                public int Next(int number) => Total += number;
            }

            private class Doubler
            {
                public virtual int Of(int number) => number * 2;
            }

            private sealed class Tripler : Doubler
            {
                public override int Of(int number) => number * 3;
            }
        }
        """;
}

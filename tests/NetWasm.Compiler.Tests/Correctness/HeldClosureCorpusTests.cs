// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Delegates over an object the same method makes, against desktop .NET: queries of several conditions, whose combined
// condition holds the ones before it, and closures over delegates. The compiler then calls the methods without the
// delegates, so each case is a way a target, a captured value or the exception of a null target could be seen to differ.
public sealed class HeldClosureCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void DelegatesOverNewObjectsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("HeldClosures", "NetWasm.Correctness.HeldClosures", Source, [.. Enumerable.Range(0, 32)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.HeldClosures;

        public class Box
        {
            public int Value;
            public Box Next;

            public int Get() => Value;
            public int Plus(int other) => Value + other;
            public virtual string Name() => "box " + Value;
        }

        public sealed class Named : Box
        {
            public override string Name() => "named " + Value;
        }

        public struct Counter
        {
            public int Count;

            public int Next() => ++Count;
        }

        public static class Extensions
        {
            public static bool IsNothing(this object value) => value is null;
        }

        public static class EntryPoint
        {
            private static string log = "";
            private static Func<int, int> kept;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                log = "";
                var values = new[] { 5, 12, 7, 30, 18, 2, 9, 24, 11, 6 };
                string text;
                try
                {
                    text = input switch
                    {
                        0 => TwoConditions(values),
                        1 => ManyConditions(values, 3),
                        2 => ChangingLimit(values),
                        3 => TwiceOver(values),
                        4 => SecondThrows(values),
                        5 => UnusedOverNull(null),
                        6 => UnusedOverNull(new Box()),
                        7 => TargetSeen(),
                        8 => Combined(),
                        9 => MadeInALoop(),
                        10 => LastIterationsObject(4),
                        11 => ReplacedDelegate(values),
                        12 => Equality(),
                        13 => OverNullStatic(null),
                        14 => Overridden(input > 3 ? new Named { Value = 4 } : new Box()),
                        15 => OverStruct(),
                        16 => Collected(values),
                        17 => WrittenAfter(input),
                        18 => Escaping(6),
                        19 => UnusedOverEither(values, true),
                        20 => UnusedOverEither(values, false),
                        21 => PassedOn(values),
                        22 => CalleeChangesWhatIsCaptured(values),
                        23 => CalleeReplacesIt(values, true),
                        24 => CalleeReplacesIt(values, false),
                        25 => CalleeKeepsIt(values),
                        26 => CalleeReturnsIt(values),
                        27 => CalleeThrowsInTheMiddle(values),
                        28 => PassedTwice(values),
                        29 => PassedInALoop(values),
                        30 => PassedToAConstructor(values),
                        _ => CountedConditions(values),
                    };
                }
                catch (Exception exception)
                {
                    text = exception is ArgumentException ? "argument" : exception is NullReferenceException ? "null" : "other";
                }
                var hash = 17;
                foreach (var character in log + text) hash = unchecked(hash * 31 + character);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoConditions(int[] values)
            {
                var low = 6;
                return $"{values.Where(value => value > low).Where(value => value % 2 == 0).Sum()},{values.Where(value => value > 100).Where(value => value > low).Count()}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ManyConditions(int[] values, int step)
            {
                var picked = values.Where(value => value > step).Where(value => value % step == 0).Where(value => value < 30).ToList();
                var chained = values.Select(value => value + step).Select(value => value * step).Select(value => $"{value}").ToArray();
                return $"{string.Join(",", picked)};{string.Join(",", chained)}";
            }

            // Each condition changes what the other compares with.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangingLimit(int[] values)
            {
                var (low, high) = (0, 40);
                var sum = values.Where(value => { high -= 2; return value > low; }).Where(value => { low++; return value < high; }).Sum();
                return $"{sum},{low},{high}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwiceOver(int[] values)
            {
                var low = 6;
                var query = values.Where(value => value > low).Where(value => value < 25);
                var first = query.Sum();
                low = 11;
                return $"{first},{query.Sum()},{query.Count()}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SecondThrows(int[] values)
            {
                var (first, second, zero) = (0, 0, 18);
                try
                {
                    return $"{values.Where(value => { first++; return value > 6; }).Where(value => { second++; return 100 / (value - zero) != 0; }).Sum()}";
                }
                catch (DivideByZeroException)
                {
                    return $"thrown {first},{second}";
                }
            }

            // Making the delegate throws when its target is null, used or not.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string UnusedOverNull(Box box)
            {
                log += "before";
                _ = new Func<int>(box.Get);
                log += "after";
                return "made";
            }

            // The target is one of two objects, one of them read again, and a sum waits below it on the stack.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string UnusedOverEither(int[] values, bool first)
            {
                var (one, two) = (new Box { Value = 1 }, new Box { Value = 2 });
                var sum = 0;
                foreach (var value in values)
                {
                    sum = value - (Ignored(first ? one : two) + sum) + Ignored(value > 9 ? one : new Box { Value = value });
                    one.Value++;
                }
                return $"{sum},{one.Value},{two.Value}";
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Ignored(Box box)
            {
                _ = new Func<int>(box.Get);
                return 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TargetSeen()
            {
                var box = new Box { Value = 3 };
                Func<int> get = box.Get;
                ((Box)get.Target).Value = 8;
                Func<int, int> closure = value => value + box.Value;
                return $"{ReferenceEquals(get.Target, box)},{get()},{box.Value},{closure.Target is null},{closure(1)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Combined()
            {
                var (one, two) = (new Box { Value = 1 }, new Box { Value = 2 });
                Func<int> first = one.Get;
                Func<int> second = two.Get;
                var both = first + second;
                one.Value = 10;
                var left = both - second;
                return $"{both()},{ReferenceEquals(both.Target, two)},{both.GetInvocationList().Length},{left()},{ReferenceEquals(left.Target, one)}";
            }

            // Each delegate keeps the object of its own iteration.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeInALoop()
            {
                var made = new List<Func<int, int>>();
                var direct = 0;
                for (var index = 0; index < 5; index++)
                {
                    var box = new Box { Value = index * 10 };
                    Func<int, int> plus = box.Plus;
                    direct += plus(index);
                    if (index % 2 == 0) made.Add(plus);
                    box.Value++;
                }
                return $"{direct};{string.Join(",", made.Select(plus => plus(100)))}";
            }

            // A local still holds the object of the iteration before, or the only one there is.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LastIterationsObject(int count)
            {
                Box last = null;
                var only = new Box { Value = 7 };
                Box same = null;
                var sum = 0;
                for (var index = 0; index < count; index++)
                {
                    var box = new Box { Value = index };
                    Func<int, int> plus = box.Plus;
                    if (last != null) last.Value = 50;
                    if (same != null) same.Value += 3;
                    sum = sum * 3 + plus(1) + only.Value;
                    last = box;
                    same = only;
                }
                return $"{sum},{last.Value},{only.Value}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReplacedDelegate(int[] values)
            {
                Func<int, int> inner = value => value + 1;
                Func<int, int> outer = value => inner(value) * 2;
                var before = outer(3);
                inner = value => value - 1;
                return $"{before},{outer(3)},{values.Select(value => outer(value)).Sum()}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Equality()
            {
                var (one, two) = (new Box { Value = 1 }, new Box { Value = 1 });
                Func<int> first = one.Get;
                Func<int> again = one.Get;
                Func<int> other = two.Get;
                return $"{first == again},{first == other},{first.Equals(again)},{ReferenceEquals(first, again)}";
            }

            // An extension method may be bound to null.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OverNullStatic(string value)
            {
                Func<bool> nothing = value.IsNothing;
                _ = new Func<bool>(value.IsNothing);
                return $"{nothing()},{nothing.Target is null}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Overridden(Box box)
            {
                Func<string> name = box.Name;
                Func<string> known = new Named { Value = 9 }.Name;
                return $"{name()},{known()}";
            }

            // The delegate counts on its own copy.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OverStruct()
            {
                var counter = new Counter { Count = 5 };
                Func<int> next = counter.Next;
                counter.Count = 100;
                return $"{next()},{next()},{counter.Count},{((Counter)next.Target).Count}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Collected(int[] values)
            {
                var box = new Box { Value = 6, Next = new Box { Value = 25 } };
                var sum = values.Where(value => { GC.Collect(); return value > box.Value; }).Where(value => value < box.Next.Value && new int[value].Length == value).Sum();
                return $"{sum},{box.Value}";
            }

            // What is captured is read when the delegate runs, on whichever path wrote it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string WrittenAfter(int input)
            {
                var limit = 1;
                Func<int, bool> above = value => value > limit;
                var before = above(5);
                if (input > 10) limit = 9;
                var after = above(5);
                (limit, var old) = (2, limit);
                return $"{before},{after},{above(5)},{old}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Escaping(int add)
            {
                var box = new Box { Value = add };
                Func<int, int> plus = box.Plus;
                kept = plus;
                var first = plus(1);
                Raise(1000);
                return $"{first},{plus(1)},{box.Value}";
            }

            private static int CountIf(int[] values, Func<int, bool> condition)
            {
                var count = 0;
                foreach (var value in values)
                {
                    if (condition(value)) count++;
                }
                return count;
            }

            private static int CountBoth(int[] values, Func<int, bool> first, Func<int, bool> second) => CountIf(values, first) * 100 + CountIf(values, second);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedOn(int[] values)
            {
                var (low, high) = (8, 20);
                return $"{CountBoth(values, value => value > low, value => value < high)},{CountIf(values, value => value > low && value < high)}";
            }

            // Both sides see what the other wrote, each time.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CalleeChangesWhatIsCaptured(int[] values)
            {
                var (limit, calls) = (4, 0);
                var first = CountIf(values, value => { calls++; return value > limit++; });
                var second = CountIf(values, value => { calls++; return value > limit; });
                return $"{first},{second},{limit},{calls}";
            }

            private static int CountOr(int[] values, Func<int, bool> condition, bool replace)
            {
                condition ??= static value => value > 100;
                if (replace) condition = static value => value % 3 == 0;
                return CountIf(values, condition);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CalleeReplacesIt(int[] values, bool replace)
            {
                var low = 9;
                return $"{CountOr(values, value => value > low, replace)},{CountOr(values, null, replace)}";
            }

            private static Func<int, bool> keptCondition;

            private static int CountAndKeep(int[] values, Func<int, bool> condition)
            {
                keptCondition = condition;
                return CountIf(values, condition);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CalleeKeepsIt(int[] values)
            {
                var low = 9;
                var first = CountAndKeep(values, value => value > low);
                low = 20;
                return $"{first},{CountIf(values, keptCondition)},{keptCondition.Target is null}";
            }

            private static Func<int, bool> Same(Func<int, bool> condition) => condition;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CalleeReturnsIt(int[] values)
            {
                var low = 9;
                Func<int, bool> condition = value => value > low;
                var same = Same(condition);
                low = 15;
                return $"{CountIf(values, same)},{ReferenceEquals(condition, same)},{CountIf(values, condition)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CalleeThrowsInTheMiddle(int[] values)
            {
                var (seen, zero) = (0, 18);
                try
                {
                    return $"{CountIf(values, value => { seen++; return 100 / (value - zero) > 0; })}";
                }
                catch (DivideByZeroException)
                {
                    return $"thrown after {seen}";
                }
                finally
                {
                    log += seen;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedTwice(int[] values)
            {
                var calls = 0;
                Func<int, bool> condition = value => ++calls % 3 == 0 && value > 1;
                return $"{CountBoth(values, condition, condition)},{condition(5)},{calls}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedInALoop(int[] values)
            {
                var text = "";
                Func<int, bool> last = null;
                for (var index = 0; index < 4; index++)
                {
                    var limit = index * 7;
                    if (last != null) text += CountIf(values, last) + ";";
                    last = value => value > limit;
                    limit++;
                    text += CountIf(values, last) + ",";
                }
                return text;
            }

            private sealed class Counting(Func<int, bool> condition)
            {
                public int Count(int[] values) => CountIf(values, condition);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedToAConstructor(int[] values)
            {
                var low = 6;
                var counting = new Counting(value => value > low);
                var first = counting.Count(values);
                low = 12;
                return $"{first},{counting.Count(values)}";
            }

            // The queries whose count runs in a method that takes the combined condition.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CountedConditions(int[] values)
            {
                var (low, list) = (6, values.ToList());
                return $"{values.Where(value => value > low).Where(value => value % 2 == 0).Count()},{list.Where(value => value > low).Where(value => value < 25).Count()}," +
                    $"{values.Any(value => value > low * 4)},{list.All(value => value < low)},{values.Count(value => value < low)},{list.Exists(value => value == low)}," +
                    $"{Array.FindIndex(values, value => value > low * 3)},{list.FindLast(value => value < low)},{list.RemoveAll(value => value > low)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Raise(int by) => ((Box)kept.Target).Value += by;
        }
        """;
}

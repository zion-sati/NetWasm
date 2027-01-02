// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Objects that nothing uses, made of three values and more, against desktop .NET. The compiler does not make them, so each
// case is a way that could be seen: what their arguments do and in which order, what waits below them on the stack, and
// constructors that do more than keep what they are given. And delegates that a called method makes over its arguments.
public sealed class UnusedObjectCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ObjectsNothingUsesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("UnusedObjects", "NetWasm.Correctness.UnusedObjects", Source, [.. Enumerable.Range(0, 24)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.UnusedObjects;

        public struct Pair
        {
            public long First;
            public double Second;
        }

        public class Three(object one, object two, object three)
        {
            public object One = one, Two = two, Three_ = three;
        }

        public sealed class Five(int one, object two, int three, object four, int five) : Three(two, four, null)
        {
            public int First = one, Third = three, Fifth = five;
        }

        public sealed class Mixed(long one, double two, Pair three, string four, float five, byte six)
        {
            public long One = one;
            public double Two = two;
            public Pair Three = three;
            public string Four = four;
            public float Five = five;
            public byte Six = six;
        }

        public sealed class Checked
        {
            public string Name;
            public int Low, High;

            public Checked(string name, int low, int high)
            {
                Name = name ?? throw new ArgumentNullException(nameof(name));
                (Low, High) = (low, high);
            }
        }

        public sealed class Counted
        {
            public static int Made;
            public int One, Two, Three;

            public Counted(int one, int two, int three)
            {
                (One, Two, Three) = (one, two, three);
                Made++;
            }
        }

        public sealed class Registered
        {
            public static Registered Last;
            public int One, Two, Three;

            public Registered(int one, int two, int three)
            {
                (One, Two, Three) = (one, two, three);
                Last = this;
            }
        }

        public sealed class Announced(int one, int two, int three)
        {
            static Announced() => EntryPoint.Started++;

            public int Sum = one, Two = two, Three = three;
        }

        public class Generic<T>(T one, T two, T three)
        {
            public T One = one, Two = two, Three = three;
        }

        public class Maker
        {
            public int Value;

            // Neither reads its receiver before the delegate runs.
            public Func<int, int> Adder(int one, int two) => value => value + one * two;
            public Func<int, int> Own(int one) => value => value + one + Value;
        }

        public static class EntryPoint
        {
            public static int Started;
            private static string log = "";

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
                        0 => InOrder(),
                        1 => SecondArgumentThrows(values),
                        2 => ThrowsInATry(values),
                        3 => ArgumentsWithBranches(values.Length),
                        4 => Nested(),
                        5 => OfEveryKind(values.Length),
                        6 => ChecksItsArguments(null),
                        7 => ChecksItsArguments("name"),
                        8 => CountsItself(),
                        9 => RegistersItself(),
                        10 => StartsItsType(),
                        11 => OnOnePath(values, true),
                        12 => OnOnePath(values, false),
                        13 => AboveOthers(values),
                        14 => ReadsNull(null),
                        15 => InAFinally(values),
                        16 => OfGenericType(values.Length, "text"),
                        17 => MadeByAnother(values),
                        18 => TwoOfOneMaker(),
                        19 => ByNoMaker(null),
                        20 => ByAMaker(new Maker { Value = 7 }),
                        21 => MadeAndDropped(null),
                        22 => ConditionsOfAMaker(values),
                        _ => LeftWhileMaking(values),
                    };
                }
                catch (Exception exception)
                {
                    text = NameOf(exception);
                }
                var hash = 17;
                foreach (var character in log + text) hash = unchecked(hash * 31 + character);
                return hash;
            }

            // A program reads type names from a file beside its module, which the harness does not load.
            private static string NameOf(Exception exception) => exception switch
            {
                ArgumentNullException => "argument null",
                IndexOutOfRangeException => "index out of range",
                InvalidOperationException => "invalid operation",
                NullReferenceException => "null reference",
                _ => "another",
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Log(int value)
            {
                log += value + ";";
                return value;
            }

            private static object Boxed(int value) => Log(value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InOrder()
            {
                _ = new Three(Boxed(1), Boxed(2), Boxed(3));
                _ = new Five(Log(4), Boxed(5), Log(6), Boxed(7), Log(8));
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SecondArgumentThrows(int[] values)
            {
                _ = new Generic<int>(Log(1), values[Log(10)], Log(3));
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThrowsInATry(int[] values)
            {
                var caught = 0;
                for (var index = 7; index < 13; index++)
                {
                    try
                    {
                        _ = new Generic<int>(values[index], 100 / (values[index] - 24 + index - index), Log(index));
                        caught += 10;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        caught++;
                    }
                    catch (DivideByZeroException)
                    {
                        caught += 100;
                    }
                }
                return $"{caught}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ArgumentsWithBranches(int length)
            {
                for (var index = 0; index < length; index++)
                    _ = new Five(index > 3 ? Log(index) : 0, index % 2 == 0 ? "even" : Boxed(index), Log(-index), index is 2 or 5 ? Boxed(50) : null, index);
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested()
            {
                _ = new Three(new Three(Boxed(1), new Five(Log(2), null, Log(3), new object(), 4), Boxed(5)), new Generic<int>(6, Log(7), 8), Boxed(9));
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OfEveryKind(int length)
            {
                var pair = new Pair { First = length, Second = length / 4.0 };
                var sum = 0.0;
                for (var index = 0; index < length; index++)
                {
                    _ = new Mixed((long)index << 40, index * 0.5, pair, "four", index, (byte)Log(index));
                    pair.First++;
                    sum += pair.First * pair.Second;
                }
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChecksItsArguments(string name)
            {
                _ = new Checked(name, Log(1), Log(2));
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CountsItself()
            {
                var before = Counted.Made;
                for (var index = 0; index < 4; index++) _ = new Counted(index, index, index);
                return $"{Counted.Made - before}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RegistersItself()
            {
                _ = new Registered(3, 4, 5);
                return $"{Registered.Last.One}{Registered.Last.Two}{Registered.Last.Three}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string StartsItsType()
            {
                _ = new Announced(1, 2, 3);
                return $"{Started}";
            }

            // The object is dropped where two ways meet, one of which brought another.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OnOnePath(int[] values, bool made)
            {
                var count = 0;
                foreach (var value in values)
                {
                    Ignore(made && value > 6 ? new Three(value, Boxed(value), null) : Kept(value));
                    count += value;
                }
                return $"{count}";
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void Ignore(Three value)
            {
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Three Kept(int value) => new(value, Boxed(-value), value);

            // Sums wait on the stack while the object comes and goes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string AboveOthers(int[] values)
            {
                var sum = 1;
                foreach (var value in values) sum = value - (sum ^ (Dropping(value, sum) + value * Dropping(sum, value)));
                return $"{sum}";
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Dropping(int one, int two)
            {
                var unused = new Five(one, null, two, "four", one + two);
                return one * 2 - two;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadsNull(Five five)
            {
                _ = new Generic<int>(Log(1), five.Third, Log(2));
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InAFinally(int[] values)
            {
                try
                {
                    try
                    {
                        _ = new Generic<int>(Log(1), Log(values[^1]), values[values.Length]);
                    }
                    finally
                    {
                        _ = new Generic<int>(Log(2), Log(3), Log(4));
                    }
                }
                catch (IndexOutOfRangeException) when (Dropping(Log(5), 5) == 5)
                {
                    return "caught";
                }
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OfGenericType(int length, string text)
            {
                Make(Log(length), length, 2);
                Make(text, null, text + Log(3));
                Make(new Pair { First = Log(4) }, default, default);
                return "made";
            }

            private static void Make<T>(T one, T two, T three) => _ = new Generic<T>(one, two, three);

            private static Func<int, int> Weighted(int factor, int[] added, int start) => value => value * factor + added[value % added.Length] + start;

            // What the array holds is read when the delegate runs.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeByAnother(int[] values)
            {
                var weigh = Weighted(3, values, Log(1));
                var first = weigh(4);
                values[4] = 1000;
                return $"{first},{weigh(4)},{Weighted(2, values, 0)(4)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoOfOneMaker()
            {
                var (one, two) = (Counting(5), Counting(5));
                one();
                one();
                return $"{one()},{two()},{ReferenceEquals(one.Target, two.Target)},{one == two},{Counting(9)()}";
            }

            private static Func<int> Counting(int from) => () => from++;

            // The call throws, not the delegate it would have made.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ByNoMaker(Maker maker)
            {
                var add = maker.Adder(Log(2), Log(3));
                log += "made";
                return $"{add(1)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ByAMaker(Maker maker)
            {
                var own = maker.Own(1);
                var before = own(1);
                maker.Value = 70;
                return $"{before},{own(1)},{maker.Adder(2, 3)(1)}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeAndDropped(Maker maker)
            {
                _ = Weighted(Log(1), null, Log(2));
                log += "between";
                _ = maker.Own(Log(3));
                return "made";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ConditionsOfAMaker(int[] values)
            {
                var query = values.Where(Between(4, 25)).Where(Between(6, 100)).Where(Between(0, 20));
                var first = query.Sum();
                values[0] = 19;
                return $"{first},{query.Sum()},{query.Count()}";
            }

            private static Func<int, bool> Between(int low, int high) => value => { log += low < value ? "+" : "-"; return low < value && value < high; };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LeftWhileMaking(int[] values)
            {
                foreach (var value in values)
                {
                    if (value > 10)
                    {
                        _ = new Generic<int>(Log(value), Log(value + 1), value > 25 ? throw new InvalidOperationException() : Log(value + 2));
                        continue;
                    }
                    _ = new Generic<int>(value, value, value);
                }
                return "made";
            }
        }
        """;
}

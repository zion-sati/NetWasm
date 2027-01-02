// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Iterators whose state counts, against desktop .NET: Take's, which counts what it took in its state and so must never come
// back to the start, and hand-written ones that count to a few values, past the number their start has, and round past the
// largest, one of them read less a number everywhere, as Take's is. The limit is none, less than none, more than the source has and the largest there is; the source ends, throws,
// changes under the loop and is null, and the loop breaks or throws. Each limit has its own copy of
// the methods beside the ones that are given it. Every step is logged. The levels are named, as None and
// O0 fuse nothing.
public sealed class CountedIteratorCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void IteratorsThatCountMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("CountedIterators", "NetWasm.Correctness.CountedIterators", Source, [.. Enumerable.Range(0, 108 + Limits.Length * 11)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    private static readonly string[] Limits = ["0", "1", "3", "-4", "50", "int.MaxValue"];

    internal static readonly string Source = Shared.Replace("CASES", string.Concat(Limits.Select(static (limit, index) =>
        $"                {index} => Run{index}(which % 11),\n")), StringComparison.Ordinal) +
        string.Concat(Limits.Select(static (limit, index) =>
            Fixed.Replace("INDEX", index.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("LIMIT", limit, StringComparison.Ordinal)));

    private const string Shared = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.CountedIterators;

        public sealed class RefusedException(string message) : Exception(message);

        // Its state is its position plus one, as a sequence of an array's is, and wraps round where told to start high.
        public sealed class Steps(int first, int step, int last) : IEnumerable<int>, IEnumerator<int>
        {
            private int _state = first;
            private int _current;

            public int Current => _current;

            object IEnumerator.Current => _current;

            public IEnumerator<int> GetEnumerator() => this;

            IEnumerator IEnumerable.GetEnumerator() => this;

            public bool MoveNext()
            {
                if (_state == 1)
                {
                    EntryPoint.Log("start");
                    _current = -1;
                }
                else if (_state == last)
                {
                    EntryPoint.Log("last");
                    return false;
                }
                else
                {
                    _current = _state;
                }
                _state += step;
                return true;
            }

            public void Reset() => throw new NotSupportedException();

            public void Dispose() => EntryPoint.Log("disposed at " + _state);
        }

        // It tests its number and the one three further on, or three back, which it keeps in a local. Close to the largest number
        // the one further on is among the smallest while the number is still large, and so the other way at the smallest; the
        // source goes on until the number itself is past the end. Each choice calls a method, so that it stays a branch: one between
        // two constants becomes a select, which knowing the number's range does not change.
        public sealed class Ahead(int first, int count) : IEnumerable<int>, IEnumerator<int>
        {
            private int _number = first;
            private int _left = count;
            private int _current;

            public int Current => _current;

            object IEnumerator.Current => _current;

            public IEnumerator<int> GetEnumerator() => this;

            IEnumerator IEnumerable.GetEnumerator() => this;

            public bool MoveNext()
            {
                if (_left == 0) return false;
                _left--;
                var ahead = unchecked(_number + 3);
                if (ahead <= 3)
                {
                    if (_number > 100) _current = EntryPoint.Took(-1);
                    else _current = EntryPoint.Took(-2);
                }
                else
                {
                    if (_number < -100) _current = EntryPoint.Took(-3);
                    else _current = EntryPoint.Took(4);
                }
                _number = unchecked(_number + 1);
                return true;
            }

            public void Reset() => throw new NotSupportedException();

            public void Dispose()
            {
            }
        }

        public sealed class Behind(int first, int count) : IEnumerable<int>, IEnumerator<int>
        {
            private int _number = first;
            private int _left = count;
            private int _current;

            public int Current => _current;

            object IEnumerator.Current => _current;

            public IEnumerator<int> GetEnumerator() => this;

            IEnumerator IEnumerable.GetEnumerator() => this;

            public bool MoveNext()
            {
                if (_left == 0) return false;
                _left--;
                var behind = unchecked(_number - 3);
                if (behind >= 3)
                {
                    if (_number < -100) _current = EntryPoint.Took(-1);
                    else _current = EntryPoint.Took(-2);
                }
                else
                {
                    if (_number > 100) _current = EntryPoint.Took(-3);
                    else _current = EntryPoint.Took(4);
                }
                _number = unchecked(_number - 1);
                return true;
            }

            public void Reset() => throw new NotSupportedException();

            public void Dispose()
            {
            }
        }

        // What it gives is its state less three, which it orders and tests against a limit, and its state is one only at the start.
        // From close to the largest number the state goes round to the smallest while what it gives is still among the largest.
        public sealed class LessThan(int first, int limit, int count) : IEnumerable<int>, IEnumerator<int>
        {
            private int _state = first;
            private int _left = count;
            private int _current;

            public int Current => _current;

            object IEnumerator.Current => _current;

            public IEnumerator<int> GetEnumerator() => this;

            IEnumerator IEnumerable.GetEnumerator() => this;

            public bool MoveNext()
            {
                var given = unchecked(_state - 3);
                if (_left == 0 || given >= limit) return false;
                _left--;
                if (_state == 1) EntryPoint.Log("start");
                if (_state == int.MinValue + 1) EntryPoint.Log("round");
                if (given < -1) _current = EntryPoint.Took(-given);
                else _current = EntryPoint.Took(given);
                _state = unchecked(_state + 1);
                return true;
            }

            public void Reset() => throw new NotSupportedException();

            public void Dispose() => EntryPoint.Log("ends at " + unchecked(_state + 5));
        }

        public static partial class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = "";
                var limit = (input % 6) switch { 0 => 0, 1 => 1, 2 => 3, 3 => -4, 4 => 50, _ => int.MaxValue };
                try
                {
                    Log(input >= 108 ? WithConstant(input - 108) : (input / 6) switch
                    {
                        0 => Limited(List(9), limit) + "," + Guarded(List(9), limit),
                        1 => LimitedLogged(List(7), limit, refused: -1).ToString(),
                        2 => LimitedLogged(List(7), limit, refused: 4).ToString(),
                        3 => LimitedOwn(Numbers(6), limit, refused: -1).ToString(),
                        4 => LimitedOwn(Numbers(6), limit, refused: 4).ToString(),
                        5 => Changed(List(6), limit).ToString(),
                        6 => Limited(input % 2 == 0 ? null : [], limit).ToString(),
                        7 => MappedAfter(List(8), limit),
                        8 => Broken(List(9), limit).ToString(),
                        9 => ByHand(List(5), limit),
                        10 => Twice(List(6), limit),
                        11 => FixedLimit(List(input % 6 + 1)).ToString(),
                        12 => Counting(input % 6),
                        13 => FromTheMiddle(List(9), limit).ToString(),
                        14 => InATry(List(5), limit),
                        15 => LessThree(input % 6),
                        16 => OfAnArray(Numbers(9), limit) + "," + OfAnArray([], limit),
                        _ => OfAnArray(null, limit).ToString(),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + exception switch
                    {
                        RefusedException => exception.Message,
                        ArgumentNullException missing => "no " + missing.ParamName,
                        InvalidOperationException => "changed",
                        _ => "another",
                    });
                }
                var hash = 17;
                foreach (var character in s_log) hash = unchecked(hash * 31 + character);
                return hash;
            }

            // Where returns the empty array itself for one, which has an enumerator of its own.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OfAnArray(int[] numbers, int count)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => (number & 1) == 0).Take(count)) sum = sum * 10 + number;
                return sum;
            }

            private static string WithConstant(int which) => (which / 11) switch
            {
        CASES
                _ => "",
            };

            public static void Log(string text) => s_log += text + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            internal static int[] Numbers(int count)
            {
                var numbers = new int[count];
                for (var index = 0; index < count; index++) numbers[index] = index * 7 % 10;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            internal static List<int> List(int count) => new(Numbers(count));

            [MethodImpl(MethodImplOptions.NoInlining)]
            internal static int Took(int choice) => choice;

            internal static bool Keep(int number, int refused)
            {
                Log("ask " + number);
                return number == refused ? throw new RefusedException("no " + number) : number != 1;
            }

            private static IEnumerable<int> Logged(int[] numbers, int refused)
            {
                Log("starts");
                try
                {
                    foreach (var number in numbers)
                    {
                        if (number == refused) throw new RefusedException("refused " + number);
                        Log("gives " + number);
                        yield return number;
                    }
                    Log("ends");
                }
                finally
                {
                    Log("closed");
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Limited(List<int> numbers, int count)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => (number & 1) == 0).Take(count)) sum = sum * 10 + number;
                return sum;
            }

            // What the caller rules out leaves Take's own tests of the limit with one answer.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Guarded(List<int> numbers, int count)
            {
                if (count <= 0) return -1;
                long sum = 0;
                foreach (var number in numbers.Where(static number => (number & 1) == 1).Take(count)) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LimitedLogged(List<int> numbers, int count, int refused)
            {
                long sum = 0;
                foreach (var number in numbers.Where(number => Keep(number, refused)).Take(count))
                {
                    Log("got " + number);
                    sum = sum * 10 + number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LimitedOwn(int[] numbers, int count, int refused)
            {
                long sum = 0;
                foreach (var number in Logged(numbers, refused).Take(count))
                {
                    Log("got " + number);
                    sum = sum * 10 + number;
                }
                return sum;
            }

            // The list grows while the query runs, so its enumerator throws unless the limit ends it first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Changed(List<int> numbers, int count)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => number != 7).Take(count))
                {
                    Log("got " + number);
                    if (sum == 0) numbers.Add(5);
                    sum = sum * 10 + number + 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MappedAfter(List<int> numbers, int count)
            {
                var text = "";
                foreach (var name in numbers.Where(static number => number > 2).Take(count).Select(static number => "n" + number)) text += name;
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Broken(List<int> numbers, int count)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => number != 0).Take(count))
                {
                    if (number == 1) break;
                    if (number == 8) throw new RefusedException("consumer after " + sum);
                    sum = sum * 10 + number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ByHand(List<int> numbers, int count)
            {
                var text = "";
                var each = numbers.Where(static number => number != 1).Take(count).GetEnumerator();
                while (each.MoveNext()) text += each.Current + ",";
                text += each.MoveNext() ? "more" : "done";
                each.Dispose();
                each.Dispose();
                return text + (each.MoveNext() ? "more" : "done");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Twice(List<int> numbers, int count)
            {
                var query = numbers.Where(static number => number != 4).Take(count);
                var text = "";
                foreach (var number in query)
                {
                    text += number + ",";
                    if (number == 8) break;
                }
                numbers.Add(2);
                foreach (var number in query) text += number + ".";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long FixedLimit(List<int> numbers)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => number != 7).Take(3)) sum = sum * 10 + number;
                return sum;
            }

            // From below the start's number, up to it and past it, down to it, round past the largest, and the last at once.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Counting(int which) => which switch
            {
                0 => Counted(-2, 1, 4),
                1 => Counted(5, -1, -2),
                2 => Counted(int.MaxValue - 1, 1, int.MinValue + 1),
                3 => Counted(2, 3, 11),
                4 => Counted(int.MinValue + 2, -1, int.MaxValue - 1),
                _ => Counted(4, 1, 4) + LookingAhead(int.MaxValue - 6, 14) + LookingAhead(-4, 12) + LookingBehind(int.MinValue + 6, 14) + LookingBehind(9, 12),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LookingAhead(int first, int count)
            {
                var text = "";
                foreach (var number in new Ahead(first, count)) text += number + ";";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LookingBehind(int first, int count)
            {
                var text = "";
                foreach (var number in new Behind(first, count)) text += number + ";";
                return text;
            }

            private static string LessThree(int which) => which switch
            {
                0 => FromTheStart(4, 50),
                1 => FromTheStart(-2, 50),
                2 => FromTheStart(int.MaxValue, 7),
                3 => RoundTheEnd(int.MaxValue, 9),
                4 => RoundTheEnd(int.MaxValue - 1, 9) + RoundTheEnd(5, 9),
                _ => FromBelow(3, 50) + FromBelow(int.MinValue, 50),
            };

            // Each start is a constant of its own method, which the state is then known to be set to.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FromTheStart(int limit, int count)
            {
                var text = "";
                foreach (var number in new LessThan(1, limit, count)) text += number + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RoundTheEnd(int limit, int count)
            {
                var text = "";
                foreach (var number in new LessThan(int.MaxValue - 1, limit, count)) text += number + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FromBelow(int limit, int count)
            {
                var text = "";
                foreach (var number in new LessThan(-2, limit, count)) text += number + ",";
                return text;
            }

            private static string Counted(int first, int step, int last)
            {
                var text = "";
                foreach (var number in new Steps(first, step, last)) text += number + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long FromTheMiddle(List<int> numbers, int count)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => number != 1).Skip(2).Take(count)) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InATry(List<int> numbers, int count)
            {
                var text = "";
                for (var round = 0; round < 2; round++)
                {
                    try
                    {
                        foreach (var number in numbers.Where(number => Keep(number, refused: 8)).Take(count - round)) text += number + ",";
                    }
                    catch (RefusedException exception)
                    {
                        text += "caught " + exception.Message;
                    }
                    finally
                    {
                        Log("left");
                    }
                }
                return text;
            }
        }
        """;

    private const string Fixed = """


        public static partial class EntryPoint
        {
            private static string RunINDEX(int which) => which switch
            {
                0 => LimitedINDEX(List(9)).ToString(),
                1 => LoggedINDEX(List(7), refused: -1).ToString(),
                2 => LoggedINDEX(List(7), refused: 4).ToString(),
                3 => ChangedINDEX(List(6)).ToString(),
                4 => LimitedINDEX(null).ToString(),
                5 => LimitedINDEX([]).ToString(),
                6 => BrokenINDEX(List(9)).ToString(),
                7 => BrokenINDEX(List(3)).ToString(),
                8 => OfAnArrayINDEX(Numbers(9)) + "," + OfAnArrayINDEX([]),
                9 => OfAnArrayINDEX(null).ToString(),
                _ => InALoopINDEX(List(5)),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OfAnArrayINDEX(int[] numbers)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => (number & 1) == 0).Take(LIMIT)) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LimitedINDEX(List<int> numbers)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => (number & 1) == 0).Take(LIMIT)) sum = sum * 10 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LoggedINDEX(List<int> numbers, int refused)
            {
                long sum = 0;
                foreach (var number in numbers.Where(number => Keep(number, refused)).Take(LIMIT))
                {
                    Log("got " + number);
                    sum = sum * 10 + number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ChangedINDEX(List<int> numbers)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => number != 7).Take(LIMIT))
                {
                    Log("got " + number);
                    if (sum == 0) numbers.Add(5);
                    sum = sum * 10 + number + 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long BrokenINDEX(List<int> numbers)
            {
                long sum = 0;
                foreach (var number in numbers.Where(static number => number != 0).Take(LIMIT))
                {
                    if (number == 1) break;
                    if (number == 4) throw new RefusedException("consumer after " + sum);
                    sum = sum * 10 + number;
                }
                return sum;
            }

            // The state starts again each time round, and what the last time left must not be read.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoopINDEX(List<int> numbers)
            {
                var text = "";
                for (var round = 0; round < 3; round++)
                {
                    foreach (var number in numbers.Where(number => number > round * 2).Take(LIMIT)) text += number + ",";
                    text += "|";
                }
                return text;
            }
        }
        """;
}

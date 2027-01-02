// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over an array through its enumerator, as queries, iterators and foreach over IEnumerable<T> make, against desktop .NET, over
// no, one and two elements, one vector's worth, one less and one more, and a source that ends within a vector: lambdas that take
// the index; an index whose own arithmetic overflows; an exception from the element and one from the lambda halfway, with what was
// counted and added up read after the catch, outside the loop and in it; a loop left early and gone on with; elements passed by
// reference; arrays read as another element type; jagged arrays; two loops over one array, one after and one inside the other; and
// a source that changes during the loop.
public sealed class ArrayQueryLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsOverArraysThroughTheirEnumeratorMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ArrayQueryLoops", "NetWasm.Correctness.ArrayQueryLoops", Source, [.. Enumerable.Range(0, 7 * 18)])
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

        namespace NetWasm.Correctness.ArrayQueryLoops;

        public enum Level { Low = -2, Middle = 1, High = 700 }

        public struct Point(int x, int y)
        {
            public int X = x;
            public int Y = y;
        }

        public static class EntryPoint
        {
            private static readonly int[] s_lengths = [0, 1, 2, 15, 16, 17, 37];
            private static int s_calls;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Text(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static string Text(int input)
            {
                s_calls = 0;
                var length = s_lengths[input % 7];
                var numbers = Numbers(length);
                return (input / 7) switch
                {
                    0 => Filtered(numbers) + " " + Projected(numbers) + " " + Kept(numbers),
                    1 => Overflowing(numbers) + " " + Counted(numbers),
                    2 => ElementThrows(Texts(length, length / 2)) + " " + ElementThrows(Texts(length, -1)),
                    3 => LambdaThrows(numbers, length / 2) + " " + LambdaThrows(numbers, -1),
                    4 => LeftEarly(numbers) + " " + CurrentAfter(numbers),
                    5 => ByReference(numbers),
                    6 => AsUnsigned(numbers) + " " + AsNumbers(Levels(length)),
                    7 => Jagged(length),
                    8 => Twice(numbers) + " " + Nested(numbers),
                    9 => Changed(numbers, 1) + " " + Changed(Numbers(length), 3),
                    10 => Iterated(numbers) + " " + Indexed(numbers),
                    11 => Bytes(length) + " " + Longs(length) + " " + Doubles(length) + " " + Points(length),
                    12 => CaughtInside(Texts(length, length / 2)),
                    13 => FinallyInside(numbers, length / 2),
                    14 => CheckedSum(numbers) + " " + CheckedSum(Large(length)),
                    15 => TwoIndices(numbers) + " " + IndexOnly(numbers),
                    16 => Extremes(numbers) + " " + Searched(numbers),
                    _ => Nothing(length),
                };
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Numbers(int length)
            {
                var numbers = new int[length];
                for (var index = 0; index < length; index++) numbers[index] = index * 7919 % 23 - 9;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Large(int length)
            {
                var numbers = new int[length];
                for (var index = 0; index < length; index++) numbers[index] = 300_000_000 + index;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string[] Texts(int length, int missing)
            {
                var texts = new string[length];
                for (var index = 0; index < length; index++) texts[index] = index == missing ? null : new string('x', index % 5);
                return texts;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Level[] Levels(int length)
            {
                var levels = new Level[length];
                for (var index = 0; index < length; index++) levels[index] = (index % 3) switch { 0 => Level.Low, 1 => Level.Middle, _ => Level.High };
                return levels;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Filtered(int[] numbers)
            {
                var sum = 0;
                foreach (var number in numbers.Where((number, index) => ((number ^ index) & 1) == 0)) sum += number * 3;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Projected(int[] numbers) => numbers.Select((number, index) => number * 5 + index).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Kept(int[] numbers)
            {
                var sum = 0;
                foreach (var number in numbers.Where((_, index) => index > 1 && index < 30)) sum += number;
                return sum;
            }

            // The product passes the largest int at the twelfth element.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Overflowing(int[] numbers)
            {
                int sum = 0, count = 0;
                try
                {
                    foreach (var product in numbers.Select((number, index) => checked(index * 195_225_786 + number - number)))
                    {
                        count++;
                        sum ^= product;
                    }
                }
                catch (OverflowException)
                {
                    return "overflow " + count + " " + sum;
                }
                return count + " " + sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Counted(int[] numbers)
            {
                var place = int.MaxValue - 16;
                var sum = 0;
                try
                {
                    foreach (var number in (IEnumerable<int>)numbers)
                    {
                        place = checked(place + 1);
                        sum += number;
                    }
                }
                catch (OverflowException)
                {
                    return "overflow " + place + " " + sum;
                }
                return place + " " + sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ElementThrows(string[] texts)
            {
                int sum = 0, count = 0;
                try
                {
                    foreach (var text in texts.Where((_, index) => index != 1))
                    {
                        count++;
                        sum += text.Length;
                    }
                }
                catch (NullReferenceException)
                {
                    return "null " + count + " " + sum;
                }
                return count + " " + sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LambdaThrows(int[] numbers, int last)
            {
                int sum = 0, count = 0, seen = -1;
                try
                {
                    foreach (var number in numbers.Select((number, index) =>
                             {
                                 seen = index;
                                 return index == last ? throw new InvalidOperationException("at " + index) : number + index;
                             }))
                    {
                        count++;
                        sum += number;
                    }
                }
                catch (InvalidOperationException exception)
                {
                    return exception.Message + " " + count + " " + sum + " " + seen;
                }
                return count + " " + sum + " " + seen;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LeftEarly(int[] numbers)
            {
                int first = 0, second = 0, taken = 0;
                using var items = numbers.Where((number, index) => index % 4 != 3).GetEnumerator();
                while (items.MoveNext())
                {
                    first += items.Current;
                    if (++taken == 5) break;
                }
                while (items.MoveNext()) second = second * 3 + items.Current;
                return first + " " + second + " " + taken + " " + items.MoveNext();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CurrentAfter(int[] numbers)
            {
                var items = ((IEnumerable<int>)numbers).GetEnumerator();
                var sum = 0;
                while (items.MoveNext()) sum += items.Current;
                try
                {
                    return sum + " " + items.Current;
                }
                catch (InvalidOperationException)
                {
                    return sum + " none";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ByReference(int[] numbers)
            {
                int sum = 0, last = 0;
                foreach (var number in (IEnumerable<int>)numbers)
                {
                    var own = number;
                    Double(ref own);
                    Halve(own + 1, out last);
                    sum += own - last;
                }
                foreach (var number in numbers.Select((number, index) => Moved(ref number, ref index))) sum = sum * 5 + number;
                return sum + " " + last;
            }

            private static void Double(ref int number) => number *= 2;

            private static void Halve(int number, out int half) => half = number / 2;

            private static int Moved(ref int number, ref int index)
            {
                number += index;
                index += 100;
                return number ^ index;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string AsUnsigned(int[] numbers)
            {
                ulong sum = 0;
                uint most = 0;
                foreach (var number in (IEnumerable<uint>)(object)numbers)
                {
                    sum += number;
                    if (number > most) most = number;
                }
                foreach (var number in ((IEnumerable<uint>)(object)numbers).Where((number, index) => (number + (uint)index) % 3 != 0)) sum ^= number;
                return sum + " " + most;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string AsNumbers(Level[] levels)
            {
                var sum = 0;
                foreach (var level in (IEnumerable<int>)(object)levels) sum += level;
                foreach (var level in levels.Where((level, index) => level != Level.Middle || index > 5)) sum = sum * 3 + (int)level;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Jagged(int length)
            {
                var rows = new int[length][];
                for (var row = 0; row < length; row++) rows[row] = Numbers(row % 19);
                int sum = 0, count = 0;
                foreach (var row in rows.Where((row, index) => index % 5 != 2))
                {
                    foreach (var number in row.Select((number, index) => number - index)) sum += number;
                    foreach (var number in (IEnumerable<int>)row) count += number > 0 ? 1 : 0;
                }
                return sum + " " + count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Twice(int[] numbers)
            {
                int first = 0, second = 0;
                foreach (var number in numbers.Where((number, index) => (index & 1) == 0)) first += number;
                foreach (var number in numbers.Where((number, index) => (index & 1) != 0)) second += number;
                return first + " " + second;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(int[] numbers)
            {
                int sum = 0, steps = 0;
                foreach (var outer in numbers.Select((number, index) => number + index))
                {
                    foreach (var inner in numbers.Where((number, index) => number + index > outer))
                    {
                        sum += inner;
                        steps++;
                    }
                }
                return sum + " " + steps;
            }

            // Every element doubles the one so many places on.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(int[] numbers, int distance)
            {
                int sum = 0, place = 0;
                foreach (var number in (IEnumerable<int>)numbers)
                {
                    if (place + distance < numbers.Length) numbers[place + distance] = number * 2 + 1;
                    place++;
                    sum += number;
                }
                foreach (var number in numbers.Select((number, index) => number ^ index))
                {
                    if (numbers.Length > 2) numbers[^1] = number & 63;
                    sum += number;
                }
                return sum + " " + place;
            }

            private static IEnumerable<int> Even(int[] numbers)
            {
                foreach (var number in (IEnumerable<int>)numbers)
                {
                    s_calls++;
                    if ((number & 1) == 0) yield return number;
                }
            }

            private static IEnumerable<int> Placed(IEnumerable<int> numbers)
            {
                var place = -1;
                foreach (var number in numbers)
                {
                    checked
                    {
                        place++;
                    }
                    yield return number * place;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Iterated(int[] numbers)
            {
                var sum = 0;
                foreach (var number in Even(numbers)) sum += number;
                return sum + " " + s_calls;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Indexed(int[] numbers)
            {
                var sum = 0;
                foreach (var number in Placed(numbers)) sum += number;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Bytes(int length)
            {
                var bytes = new byte[length];
                for (var index = 0; index < length; index++) bytes[index] = (byte)(index * 37);
                var sum = 0;
                foreach (var value in (IEnumerable<byte>)bytes) sum += value;
                foreach (var value in bytes.Select((value, index) => (byte)(value + index))) sum += value;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Longs(int length)
            {
                var longs = new long[length];
                for (var index = 0; index < length; index++) longs[index] = (long)index << 40;
                long sum = 0;
                foreach (var value in longs.Where((value, index) => index != 7)) sum += value;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Doubles(int length)
            {
                var doubles = new double[length];
                for (var index = 0; index < length; index++) doubles[index] = index % 3 == 1 ? 0.1 : index * 1e8;
                double sum = 0;
                foreach (var value in doubles.Select((value, index) => value * index)) sum += value;
                return BitConverter.DoubleToInt64Bits(sum).ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Points(int length)
            {
                var points = new Point[length];
                for (var index = 0; index < length; index++) points[index] = new(index, -3 * index);
                var sum = 0;
                foreach (var point in points.Where((point, index) => point.X == index && (index & 2) == 0)) sum += point.X * 4 + point.Y;
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CaughtInside(string[] texts)
            {
                int sum = 0, count = 0, missing = 0;
                foreach (var text in (IEnumerable<string>)texts)
                {
                    try
                    {
                        sum += text.Length;
                        count++;
                    }
                    catch (NullReferenceException)
                    {
                        missing = count + 1;
                    }
                }
                return sum + " " + count + " " + missing;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FinallyInside(int[] numbers, int last)
            {
                int sum = 0, ended = 0;
                try
                {
                    foreach (var number in numbers.Select((number, index) => index == last ? throw new InvalidOperationException() : number))
                    {
                        try
                        {
                            sum += number;
                        }
                        finally
                        {
                            ended++;
                        }
                    }
                }
                catch (InvalidOperationException)
                {
                    return "thrown " + sum + " " + ended;
                }
                return sum + " " + ended;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CheckedSum(int[] numbers)
            {
                int sum = 0, count = 0;
                try
                {
                    foreach (var number in (IEnumerable<int>)numbers)
                    {
                        sum = checked(sum + number);
                        count++;
                    }
                }
                catch (OverflowException)
                {
                    return "overflow " + sum + " " + count;
                }
                return sum + " " + count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoIndices(int[] numbers)
            {
                var sum = 0;
                foreach (var number in numbers.Where((number, index) => index % 3 != 1).Select((number, index) => number * 7 + index)) sum += number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IndexOnly(int[] numbers)
            {
                var sum = 0;
                foreach (var place in numbers.Select((_, index) => index)) sum += place;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Extremes(int[] numbers)
            {
                int least = int.MaxValue, most = int.MinValue;
                foreach (var number in (IEnumerable<int>)numbers)
                {
                    least = Math.Min(least, number);
                    most = Math.Max(most, number);
                }
                return least + " " + most;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Searched(int[] numbers)
            {
                var place = 0;
                foreach (var number in (IEnumerable<int>)numbers)
                {
                    if (number == 11) return "at " + place;
                    place++;
                }
                return "none in " + place;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nothing(int length)
            {
                int[] none = length % 2 == 0 ? null : Numbers(length);
                try
                {
                    var sum = 0;
                    foreach (var number in (IEnumerable<int>)none) sum += number;
                    foreach (var number in none.Where((_, index) => index != 2)) sum += number;
                    return sum.ToString();
                }
                catch (NullReferenceException)
                {
                    return "null";
                }
                catch (ArgumentNullException exception)
                {
                    return exception.ParamName;
                }
            }
        }
        """;
}

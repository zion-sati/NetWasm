// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class ArraySortCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void IntrosortMatchesDesktopAcrossAlgorithmBoundariesAndOverloads() =>
        runner.Run(new(
            "ArraySortCompatibilityCorpus",
            "NetWasm.Correctness.ArraySort",
            Source,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]));

    // A primitive key sorted with the default comparer takes CoreCLR's direct-comparison sort, which the delegate
    // sort must not tell apart: every primitive across the insertion-sort and introsort sizes, NaNs and signed zeros in
    // their exact bit patterns and places, every way to ask for the default comparer or another one, keys with values,
    // subranges, and the length checks.
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O3)]
    public void PrimitiveSortsMatchDesktopBitForBit(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ArraySortPrimitiveCorpus",
            "NetWasm.Correctness.ArraySortPrimitive",
            PrimitiveSource,
            [0, 1, 2, 3, 4, 5, 6, 7])
        {
            Optimization = optimization,
        });

    private const string PrimitiveSource = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.ArraySortPrimitive;

        public sealed class AscendingDoubles : IComparer<double>
        {
            public int Compare(double left, double right) => left.CompareTo(right);
        }

        public static class EntryPoint
        {
            private static readonly int[] s_lengths = [0, 1, 2, 3, 15, 16, 17, 64, 300];

            public static int Run(int input) => input switch
            {
                0 => SortEveryIntegerPrimitive(),
                1 => SortFloatingPointSpecials(),
                2 => SortWithEachComparer(),
                3 => SortKeysWithValues(),
                4 => SortSubrangesOnly(),
                5 => RejectShortValues(),
                6 => SortAllNaNs(),
                _ => SortDescendingDuplicates(),
            };

            private static uint s_state;

            private static uint Next()
            {
                s_state ^= s_state << 13;
                s_state ^= s_state >> 17;
                s_state ^= s_state << 5;
                return s_state;
            }

            private static int Mix(int checksum, long value) => unchecked(checksum * 31 + (int)value ^ (int)(value >> 32));

            private static int SortAndHash<T>(Func<uint, T> make, Func<T, long> bits)
            {
                var checksum = 0;
                foreach (var length in s_lengths)
                {
                    var values = new T[length];
                    for (var index = 0; index < values.Length; index++)
                    {
                        values[index] = make(Next());
                    }
                    var keys = (T[])values.Clone();
                    var items = new int[length];
                    for (var index = 0; index < items.Length; index++)
                    {
                        items[index] = index;
                    }
                    Array.Sort(values);
                    // The same keys with values that follow them.
                    Array.Sort(keys, items);
                    foreach (var item in items)
                    {
                        checksum = Mix(checksum, item);
                    }
                    for (var index = 1; index < values.Length; index++)
                    {
                        if (Comparer<T>.Default.Compare(values[index - 1], values[index]) > 0)
                        {
                            return -1;
                        }
                    }
                    foreach (var value in values)
                    {
                        checksum = Mix(checksum, bits(value));
                    }
                }
                return checksum;
            }

            private static int SortEveryIntegerPrimitive()
            {
                s_state = 0x2545F491;
                var checksum = 0;
                checksum = Mix(checksum, SortAndHash(static seed => (byte)seed, static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => (sbyte)seed, static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => (short)(seed % 97), static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => (ushort)seed, static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => (int)seed, static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => seed, static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => (long)seed << 31 ^ seed, static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => (ulong)seed << 33 | seed, static value => (long)value));
                checksum = Mix(checksum, SortAndHash(static seed => (nint)(int)seed, static value => value));
                checksum = Mix(checksum, SortAndHash(static seed => (nuint)seed, static value => (long)value));
                checksum = Mix(checksum, SortAndHash(static seed => (char)(seed % 300), static value => value));
                return checksum;
            }

            // NaNs (with their payloads and signs), both zeros, infinities, extremes and duplicates: the sort keeps
            // each NaN and each zero where CoreCLR's sort leaves it, which the bit patterns show.
            private static double Special(uint seed) => (seed % 12) switch
            {
                0 => double.NaN,
                1 => -double.NaN,
                2 => BitConverter.Int64BitsToDouble(0x7FF8_0000_0000_0000 | seed),
                3 => 0.0,
                4 => -0.0,
                5 => double.PositiveInfinity,
                6 => double.NegativeInfinity,
                7 => double.Epsilon,
                8 => double.MaxValue,
                9 => (seed % 5) - 2.5,
                _ => (int)seed / 65536.0,
            };

            private static int SortFloatingPointSpecials()
            {
                s_state = 0x9E3779B9;
                var checksum = 0;
                checksum = Mix(checksum, SortAndHash(Special, BitConverter.DoubleToInt64Bits));
                checksum = Mix(checksum, SortAndHash(static seed => (float)Special(seed), static value => BitConverter.SingleToInt32Bits(value)));
                checksum = Mix(checksum, SortAndHash(static seed => (Half)Special(seed), static value => BitConverter.HalfToInt16Bits(value)));
                return checksum;
            }

            private static double[] Specials(int length)
            {
                var values = new double[length];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = Special(Next());
                }
                return values;
            }

            private static int Hash(ReadOnlySpan<double> values)
            {
                var checksum = 0;
                foreach (var value in values)
                {
                    checksum = Mix(checksum, BitConverter.DoubleToInt64Bits(value));
                }
                return checksum;
            }

            // The same values through every overload, with the default comparer by null and by name and with comparers
            // that are not the default one, which keep the delegate sort.
            private static int SortWithEachComparer()
            {
                s_state = 0x1234567;
                var checksum = 0;
                foreach (var length in s_lengths)
                {
                    var source = Specials(length);
                    var sorted = (double[])source.Clone();
                    Array.Sort(sorted);
                    checksum = Mix(checksum, Hash(sorted));

                    var named = (double[])source.Clone();
                    Array.Sort(named, Comparer<double>.Default);
                    var nulled = (double[])source.Clone();
                    Array.Sort(nulled, (IComparer<double>?)null);
                    var list = new List<double>(source);
                    list.Sort();
                    var span = (double[])source.Clone();
                    span.AsSpan().Sort();
                    var spanNamed = (double[])source.Clone();
                    spanNamed.AsSpan().Sort(Comparer<double>.Default);
                    if (Hash(named) != Hash(sorted) || Hash(nulled) != Hash(sorted) || Hash(list.ToArray()) != Hash(sorted) ||
                        Hash(span) != Hash(sorted) || Hash(spanNamed) != Hash(sorted))
                    {
                        return -1;
                    }

                    var custom = (double[])source.Clone();
                    Array.Sort(custom, new AscendingDoubles());
                    checksum = Mix(checksum, Hash(custom));
                    var created = (double[])source.Clone();
                    Array.Sort(created, Comparer<double>.Create(static (left, right) => right.CompareTo(left)));
                    checksum = Mix(checksum, Hash(created));
                    var comparison = (double[])source.Clone();
                    Array.Sort(comparison, static (left, right) => left.CompareTo(right));
                    checksum = Mix(checksum, Hash(comparison));
                }
                return checksum;
            }

            // Values follow their keys, NaN keys included, through Array.Sort and the span overload, and with a
            // comparer that is not the default one.
            private static int SortKeysWithValues()
            {
                s_state = 0xCAFEBABE;
                var checksum = 0;
                foreach (var length in s_lengths)
                {
                    var keys = Specials(length);
                    var items = new int[length + 3];
                    for (var index = 0; index < items.Length; index++)
                    {
                        items[index] = index;
                    }
                    var spanKeys = (double[])keys.Clone();
                    var spanItems = (int[])items.Clone();
                    var customKeys = (double[])keys.Clone();
                    var customItems = (int[])items.Clone();

                    Array.Sort(keys, items);
                    spanKeys.AsSpan().Sort(spanItems.AsSpan(0, length));
                    Array.Sort(customKeys, customItems, new AscendingDoubles());
                    checksum = Mix(checksum, Hash(keys));
                    checksum = Mix(checksum, Hash(customKeys));
                    for (var index = 0; index < items.Length; index++)
                    {
                        checksum = Mix(checksum, items[index]);
                        checksum = Mix(checksum, customItems[index]);
                        if (spanItems[index] != items[index])
                        {
                            return -1;
                        }
                    }

                    var intKeys = new int[length];
                    var words = new string[length];
                    for (var index = 0; index < length; index++)
                    {
                        intKeys[index] = (int)(Next() % 7);
                        words[index] = index.ToString();
                    }
                    Array.Sort(intKeys, words);
                    foreach (var word in words)
                    {
                        checksum = Mix(checksum, int.Parse(word));
                    }
                }
                return checksum;
            }

            // A subrange sort leaves every element outside it alone.
            private static int SortSubrangesOnly()
            {
                s_state = 0x0BADF00D;
                var values = Specials(80);
                var copy = (double[])values.Clone();
                Array.Sort(values, 7, 50);
                values.AsSpan(60, 17).Sort();
                for (var index = 0; index < values.Length; index++)
                {
                    if ((index < 7 || index >= 57 && index < 60 || index >= 77) &&
                        BitConverter.DoubleToInt64Bits(values[index]) != BitConverter.DoubleToInt64Bits(copy[index]))
                    {
                        return -1;
                    }
                }
                var keys = new int[40];
                var items = new int[40];
                for (var index = 0; index < keys.Length; index++)
                {
                    keys[index] = 40 - index;
                    items[index] = index;
                }
                Array.Sort(keys, items, 10, 20);
                for (var index = 0; index < keys.Length; index++)
                {
                    if ((index < 10 || index >= 30) && (keys[index] != 40 - index || items[index] != index))
                    {
                        return -2;
                    }
                }
                return Hash(values) ^ keys[10] * 1000 + items[10];
            }

            private static int RejectShortValues()
            {
                var result = 0;
                try
                {
                    new double[8].AsSpan().Sort(new int[7].AsSpan());
                    result -= 1000;
                }
                catch (ArgumentException)
                {
                    result += 1;
                }
                try
                {
                    Array.Sort(new int[8], new int[7]);
                    result -= 1000;
                }
                catch (ArgumentException)
                {
                    result += 10;
                }
                try
                {
                    Array.Sort(new double[8], 2, 7);
                    result -= 1000;
                }
                catch (ArgumentException)
                {
                    result += 100;
                }
                try
                {
                    Array.Sort((int[])null!);
                    result -= 1000;
                }
                catch (ArgumentNullException exception)
                {
                    result += exception.ParamName == "array" ? 1000 : 2000;
                }
                try
                {
                    Array.Sort(new long[8], -1, 2);
                    result -= 1000;
                }
                catch (ArgumentOutOfRangeException exception)
                {
                    result += exception.ParamName == "index" ? 10000 : 20000;
                }
                try
                {
                    Array.Sort(new long[8], 1, -2);
                    result -= 1000;
                }
                catch (ArgumentOutOfRangeException exception)
                {
                    result += exception.ParamName == "length" ? 100000 : 200000;
                }
                return result;
            }

            private static int SortAllNaNs()
            {
                var values = new double[33];
                var items = new int[33];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = BitConverter.Int64BitsToDouble(0x7FF8_0000_0000_0000 | (long)index);
                    items[index] = index;
                }
                var singles = new float[33];
                Array.Fill(singles, float.NaN);
                Array.Sort((double[])values.Clone());
                Array.Sort(values, items);
                Array.Sort(singles);
                var checksum = Hash(values);
                foreach (var item in items)
                {
                    checksum = Mix(checksum, item);
                }
                return checksum ^ (float.IsNaN(singles[32]) ? 1 : 0);
            }

            private static int SortDescendingDuplicates()
            {
                var values = new long[1000];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = (values.Length - index) / 3 - 100;
                }
                Array.Sort(values);
                var checksum = 0;
                foreach (var value in values)
                {
                    checksum = Mix(checksum, value);
                }
                return checksum;
            }

            public static int Trace() => 0;
        }
        """;

    private const string Source = """
        using System;
        using System.Collections;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.ArraySort;

        public sealed class DescendingComparer : IComparer<int>
        {
            public int Compare(int left, int right) => right.CompareTo(left);
        }

        public sealed class ThrowingComparer : IComparer<int>
        {
            public int Compare(int left, int right) => throw new PlannedException();
        }

        public sealed class InconsistentComparer : IComparer<int>
        {
            public int Compare(int left, int right) => -1;
        }

        public sealed class PlannedException : Exception
        {
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => SortReverse(),
                1 => SortSeededValues(),
                2 => SortDuplicatesAcrossThreshold(),
                3 => SortSubrange(),
                4 => SortPairedArrays(),
                5 => SortWithCustomComparer(),
                6 => SortListAndSubrange(),
                7 => SortNullableAndNonGenericArrays(),
                8 => PreserveComparerFailure(),
                9 => SortWithComparisonDelegate(),
                10 => BinarySearchFoundAndMissingValues(),
                11 => SortFloatingPointNaNs(),
                _ => RejectInconsistentComparer(),
            };

            private static int SortReverse()
            {
                var values = new int[257];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = values.Length - index;
                }
                Array.Sort(values);
                return Validate(values) ? Checksum(values) : -1;
            }

            private static int SortSeededValues()
            {
                var values = new int[1024];
                var state = 0x12345678U;
                for (var index = 0; index < values.Length; index++)
                {
                    state ^= state << 13;
                    state ^= state >> 17;
                    state ^= state << 5;
                    values[index] = (int)(state & 0x7fffffff);
                }
                Array.Sort(values);
                return Validate(values) ? Checksum(values) : -1;
            }

            private static int SortDuplicatesAcrossThreshold()
            {
                var values = new int[65];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = (index * 17) % 9;
                }
                Array.Sort(values);
                return Validate(values) ? Checksum(values) : -1;
            }

            private static int SortSubrange()
            {
                var values = new[] { 900, 8, 7, 6, 5, 4, 3, 2, 1, -900 };
                Array.Sort(values, 1, 8);
                return values[0] * 1000000 + values[1] * 10000 +
                    values[8] * 100 + values[9];
            }

            private static int SortPairedArrays()
            {
                var keys = new[] { 5, 1, 4, 2, 3 };
                var values = new[] { 50, 10, 40, 20, 30 };
                Array.Sort(keys, values);
                var checksum = 0;
                for (var index = 0; index < keys.Length; index++)
                {
                    if (values[index] != keys[index] * 10)
                    {
                        return -1;
                    }
                    checksum = unchecked(checksum * 31 + keys[index]);
                }
                return checksum;
            }

            private static int SortWithCustomComparer()
            {
                var values = new int[64];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = index;
                }
                Array.Sort(values, new DescendingComparer());
                for (var index = 1; index < values.Length; index++)
                {
                    if (values[index - 1] < values[index])
                    {
                        return -1;
                    }
                }
                return Checksum(values);
            }

            private static int SortListAndSubrange()
            {
                var values = new List<int>();
                for (var index = 80; index >= 1; index--)
                {
                    values.Add(index);
                }
                values.Sort();
                values.Reverse();
                values.Sort(10, 60, Comparer<int>.Default);
                var checksum = 0;
                for (var index = 0; index < values.Count; index++)
                {
                    checksum = unchecked(checksum * 31 + values[index]);
                }
                return checksum;
            }

            private static int SortNullableAndNonGenericArrays()
            {
                string?[] text = ["z", null, "a", "m"];
                Array.Sort(text);
                Array values = new object[] { 9, 2, 7, 1 };
                Array.Sort(values);
                return (text[0] is null ? 10000 : 0) + text[1]![0] * 100 +
                    (int)values.GetValue(0)! * 10 + (int)values.GetValue(3)!;
            }

            private static int PreserveComparerFailure()
            {
                try
                {
                    Array.Sort(new[] { 2, 1 }, new ThrowingComparer());
                    return -1;
                }
                catch (InvalidOperationException exception)
                {
                    return exception.InnerException is PlannedException ? 42 : -2;
                }
            }

            private static int SortWithComparisonDelegate()
            {
                var values = new[] { 3, 1, 4, 2 };
                Array.Sort(values, static (left, right) => right.CompareTo(left));
                return values[0] * 1000 + values[1] * 100 + values[2] * 10 + values[3];
            }

            private static int BinarySearchFoundAndMissingValues()
            {
                var values = new[] { -5, -1, 0, 4, 9, 12 };
                var found = Array.BinarySearch(values, 1, 4, 4, Comparer<int>.Default);
                var missing = Array.BinarySearch(values, 1, 4, 3, null);
                return found * 100 + missing;
            }

            private static int SortFloatingPointNaNs()
            {
                var doubles = new[] { 1.0, double.NaN, -2.0, double.NaN, 0.0 };
                var singles = new[] { 1.0f, float.NaN, -2.0f, float.NaN, 0.0f };
                Array.Sort(doubles);
                Array.Sort(singles);
                return double.IsNaN(doubles[0]) && double.IsNaN(doubles[1]) &&
                    doubles[2] == -2.0 && doubles[3] == 0.0 && doubles[4] == 1.0 &&
                    float.IsNaN(singles[0]) && float.IsNaN(singles[1]) &&
                    singles[2] == -2.0f && singles[3] == 0.0f && singles[4] == 1.0f
                        ? 42
                        : -1;
            }

            private static int RejectInconsistentComparer()
            {
                try
                {
                    Array.Sort(new int[64], new InconsistentComparer());
                    return -1;
                }
                catch (ArgumentException)
                {
                    return 42;
                }
            }

            private static bool Validate(int[] values)
            {
                for (var index = 1; index < values.Length; index++)
                {
                    if (values[index - 1] > values[index])
                    {
                        return false;
                    }
                }
                return true;
            }

            private static int Checksum(IReadOnlyList<int> values)
            {
                var checksum = 0;
                for (var index = 0; index < values.Count; index++)
                {
                    checksum = unchecked(checksum * 31 + values[index]);
                }
                return checksum;
            }

            public static int Trace() => 0;
        }
        """;
}

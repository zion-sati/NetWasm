// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A foreach over an argument declared as an array, through its interfaces. The array passed may be of another type than the one
// declared, which the loop's calls don't depend on, while type tests, stores and what the elements are boxed as do.
public sealed class ArrayArgumentCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ArraysOfAnotherTypeMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ArrayArguments", "NetWasm.Correctness.ArrayArguments", Source, [.. Enumerable.Range(0, 20)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ExecuteWasm64 = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ArrayArguments;

        public enum Color { Red = 3, Green = -5, Blue = 7 }

        public static class EntryPoint
        {
            private static int[] Unsigned() => (int[])(object)new uint[] { 1, 0xFFFFFFFE, 5 };

            private static int[] Colors() => (int[])(object)new[] { Color.Red, Color.Green, Color.Blue };

            public static int Trace() => 0;

            public static int Run(int input)
            {
                try
                {
                    return input switch
                    {
                        0 => Integers([4, 5, 6]),
                        1 => Integers(Unsigned()),
                        2 => Integers(Colors()),
                        3 => Integers([]),
                        4 => Integers(null),
                        5 => Objects(["a", 7, null]),
                        6 => Objects(new string[] { "a", "bc", "def" }),
                        7 => Objects(null),
                        8 => Boxed([4, 5, 6]),
                        9 => Boxed(Unsigned()),
                        10 => Boxed(Colors()),
                        11 => Boxed(null),
                        12 => BoxedObjects(new string[] { "a", "bc" }),
                        13 => Tested(new string[] { "a", "bc", "def" }) * 100 + Tested(["a", "bc"]),
                        14 => Stored(new object[] { "a", "bc" }),
                        15 => Stored(new string[] { "a", "bc" }),
                        16 => Assigned([1, 2], Unsigned(), true) * 1000 + Assigned(Colors(), null, false),
                        17 => Assigned([1, 2], null, true),
                        18 => Replaced([1, 2, 3], Colors()),
                        19 => Each<object>(new string[] { "a", "bc" }) * 1000 + Each<int>(Unsigned()) * 10 + Each<string>(["a"]),
                        _ => 0,
                    };
                }
                catch (NullReferenceException) { return -1; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Integers(int[] values)
            {
                IEnumerable<int> each = values;
                var hash = 17;
                foreach (var value in each) hash = hash * 31 + value;
                ICollection<int> counted = values;
                IReadOnlyList<int> listed = values;
                return hash * 31 + counted.Count + (listed.Count > 1 ? listed[1] : 0) + Kind(values);
            }

            private static int Kind(Array values) =>
                values.GetType() == typeof(int[]) ? 1 : values.GetType() == typeof(uint[]) ? 2 : values.GetType() == typeof(Color[]) ? 3 : 4;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Objects(object[] values)
            {
                IEnumerable<object> each = values;
                var hash = 17;
                foreach (var value in each) hash = hash * 31 + (value is string text ? text.Length : value is int number ? number : -1);
                return hash;
            }

            // The enumerator without a type argument boxes the elements as the array's own type has them.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Boxed(int[] values)
            {
                IEnumerable each = values;
                var hash = 17;
                foreach (var value in each) hash = hash * 31 + (value is int ? 1 : value is uint ? 2 : value is Color ? 3 : 4);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BoxedObjects(object[] values)
            {
                IEnumerable each = values;
                var hash = 17;
                foreach (var value in each) hash = hash * 31 + ((string)value).Length;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tested(object[] values)
            {
                IEnumerable<object> each = values;
                var sum = 0;
                foreach (var value in each) sum += ((string)value).Length;
                return sum * 4 + (values is string[] ? 1 : 0) + (values.GetType() == typeof(object[]) ? 2 : 0);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Stored(object[] values)
            {
                IEnumerable<object> each = values;
                var sum = 0;
                foreach (var value in each) sum += ((string)value).Length;
                try
                {
                    values[0] = new Version(1, 2);
                    sum += 100;
                }
                catch (ArrayTypeMismatchException) { sum += 1000; }
                foreach (var value in each) sum += value is string ? 10 : 20;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Assigned(int[] values, int[] other, bool swap)
            {
                if (swap) values = other;
                IEnumerable<int> each = values;
                var hash = 1;
                foreach (var value in each) hash = hash * 3 + value;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Replaced(int[] values, int[] other)
            {
                IEnumerable<int> before = values;
                Replace(ref values, other);
                IEnumerable<int> after = values;
                var hash = 1;
                foreach (var value in before) hash = hash * 3 + value;
                foreach (var value in after) hash = hash * 3 + value;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Replace(ref int[] values, int[] other) => values = other;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Each<T>(T[] values)
            {
                IEnumerable<T> each = values;
                var count = 0;
                foreach (var value in each) count += value is null ? 1 : value.ToString().Length;
                return count;
            }
        }
        """;
}

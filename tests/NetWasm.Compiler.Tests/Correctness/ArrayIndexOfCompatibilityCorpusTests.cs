// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Array.IndexOf<T> and LastIndexOf<T>, and List<T>'s Contains, IndexOf, LastIndexOf and Remove that call them, search a
// T whose equality is its bits (the integer primitives, char and bool) with the vectorized search, as upstream does.
// Every such type, at lengths on both sides of each vector width, with the value first, last, inside, repeated and
// missing, over subranges, with the argument checks, against desktop .NET; float and double, whose NaN and signed zeros
// compare by Equals, keep the comparer.
public sealed class ArrayIndexOfCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O3)]
    public void BitwiseSearchesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ArrayIndexOfCorpus",
            "NetWasm.Correctness.ArrayIndexOf",
            Source,
            [0, 1, 2, 3, 4, 5])
        {
            Optimization = optimization,
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.ArrayIndexOf;

        public static class EntryPoint
        {
            private static readonly int[] s_lengths = [0, 1, 2, 7, 8, 9, 15, 16, 17, 31, 32, 33, 63, 64, 65, 100];

            public static int Run(int input) => input switch
            {
                0 => SearchNarrow(),
                1 => SearchWide(),
                2 => SearchSubranges(),
                3 => SearchLists(),
                4 => RejectRanges(),
                _ => SearchFloatingPoint(),
            };

            private static int Mix(int checksum, int value) => unchecked(checksum * 31 + value);

            // Every length, the target placed at each interesting position: absent, first, last, middle, and twice.
            private static int Search<T>(Func<int, T> make, T target)
            {
                var checksum = 0;
                foreach (var length in s_lengths)
                {
                    for (var place = -1; place < 4; place++)
                    {
                        var values = new T[length];
                        for (var index = 0; index < length; index++)
                        {
                            values[index] = make(index);
                        }
                        if (length > 0 && place >= 0)
                        {
                            var at = place switch { 0 => 0, 1 => length - 1, 2 => length / 2, _ => length / 3 };
                            values[at] = target;
                            if (place == 3)
                            {
                                values[length - 1 - at] = target;
                            }
                        }
                        checksum = Mix(checksum, Array.IndexOf(values, target));
                        checksum = Mix(checksum, Array.LastIndexOf(values, target));
                        checksum = Mix(checksum, Array.IndexOf(values, target, length / 2));
                        checksum = Mix(checksum, Array.LastIndexOf(values, target, Math.Max(0, length - 1) / 2));
                    }
                }
                return checksum;
            }

            private static int SearchNarrow()
            {
                var checksum = 0;
                checksum = Mix(checksum, Search(static index => (byte)(index % 200 + 1), (byte)0));
                checksum = Mix(checksum, Search(static index => (sbyte)(index % 100 + 1), (sbyte)-1));
                checksum = Mix(checksum, Search(static index => (short)(index + 1), (short)-300));
                checksum = Mix(checksum, Search(static index => (ushort)(index + 1), (ushort)65535));
                checksum = Mix(checksum, Search(static index => (char)('a' + index % 26), (char)0xFFFF));
                checksum = Mix(checksum, Search(static index => false, true));
                return checksum;
            }

            private static int SearchWide()
            {
                var checksum = 0;
                checksum = Mix(checksum, Search(static index => index + 1, -1));
                checksum = Mix(checksum, Search(static index => (uint)index + 1, uint.MaxValue));
                checksum = Mix(checksum, Search(static index => (long)index << 33, -1L));
                checksum = Mix(checksum, Search(static index => (ulong)index + 1, ulong.MaxValue));
                checksum = Mix(checksum, Search(static index => (nint)index + 1, (nint)(-5)));
                checksum = Mix(checksum, Search(static index => (nuint)index + 1, (nuint)0));
                return checksum;
            }

            // Every start and count over a 40-element array whose value repeats, so a search past either end of its
            // range would find a match the range excludes.
            private static int SearchSubranges()
            {
                var values = new int[40];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = index % 5;
                }
                var checksum = 0;
                for (var start = 0; start <= values.Length; start++)
                {
                    for (var count = 0; count <= values.Length - start; count += 3)
                    {
                        checksum = Mix(checksum, Array.IndexOf(values, 4, start, count));
                        if (start < values.Length && count <= start + 1)
                        {
                            checksum = Mix(checksum, Array.LastIndexOf(values, 0, start, count));
                        }
                    }
                }
                return checksum;
            }

            private static int SearchLists()
            {
                var list = new List<int>();
                for (var index = 0; index < 50; index++)
                {
                    list.Add(index % 7);
                }
                // The list's array is longer than its count: a match past the count is not found.
                list.Capacity = 200;
                var checksum = 0;
                checksum = Mix(checksum, list.Contains(6) ? 1 : 0);
                checksum = Mix(checksum, list.Contains(7) ? 1 : 0);
                checksum = Mix(checksum, list.IndexOf(3));
                checksum = Mix(checksum, list.LastIndexOf(3));
                checksum = Mix(checksum, list.IndexOf(3, 20));
                checksum = Mix(checksum, list.IndexOf(3, 20, 5));
                checksum = Mix(checksum, list.Remove(5) ? list.Count : -1);
                checksum = Mix(checksum, list.IndexOf(5));
                list.RemoveRange(10, 40 - 1);
                checksum = Mix(checksum, list.Contains(6) ? 1 : 0);
                var chars = new List<char>("search me");
                checksum = Mix(checksum, chars.IndexOf('m'));
                checksum = Mix(checksum, chars.LastIndexOf('e'));
                var flags = new List<bool> { false, false, true };
                checksum = Mix(checksum, flags.IndexOf(true));
                return checksum;
            }

            private static int Expect(Action search)
            {
                try
                {
                    search();
                    return 0;
                }
                catch (ArgumentOutOfRangeException exception)
                {
                    return exception.ParamName == "startIndex" ? 1 : exception.ParamName == "count" ? 2 : 3;
                }
                catch (ArgumentNullException)
                {
                    return 4;
                }
            }

            // The range checks run before any search, with the parameter they name.
            private static int RejectRanges()
            {
                var values = new int[10];
                int[]? missing = null;
                var checksum = 0;
                checksum = Mix(checksum, Expect(() => Array.IndexOf(values, 0, 11)));
                checksum = Mix(checksum, Expect(() => Array.IndexOf(values, 0, -1)));
                checksum = Mix(checksum, Expect(() => Array.IndexOf(values, 0, 5, 6)));
                checksum = Mix(checksum, Expect(() => Array.IndexOf(values, 0, 5, -1)));
                checksum = Mix(checksum, Expect(() => Array.IndexOf(values, 0, 10, 0)));
                checksum = Mix(checksum, Expect(() => Array.IndexOf(missing!, 0)));
                checksum = Mix(checksum, Expect(() => Array.LastIndexOf(values, 0, 10)));
                checksum = Mix(checksum, Expect(() => Array.LastIndexOf(values, 0, 5, 7)));
                checksum = Mix(checksum, Expect(() => Array.LastIndexOf(values, 0, 5, -1)));
                checksum = Mix(checksum, Expect(() => Array.LastIndexOf(new int[0], 0, -1, 0)));
                checksum = Mix(checksum, Expect(() => Array.LastIndexOf(new int[0], 0, 0, 0)));
                checksum = Mix(checksum, Expect(() => Array.LastIndexOf(new int[0], 0, 1, 0)));
                checksum = Mix(checksum, Array.LastIndexOf(new int[0], 0));
                checksum = Mix(checksum, Array.IndexOf(values, 0, 10));
                return checksum;
            }

            // float and double compare by Equals: NaN finds a NaN, and either zero finds the other.
            private static int SearchFloatingPoint()
            {
                double[] doubles = [1.0, double.NaN, -0.0, 0.0, double.NaN];
                float[] singles = [0.0f, float.NaN, -0.0f];
                var checksum = 0;
                checksum = Mix(checksum, Array.IndexOf(doubles, double.NaN));
                checksum = Mix(checksum, Array.LastIndexOf(doubles, double.NaN));
                checksum = Mix(checksum, Array.IndexOf(doubles, 0.0));
                checksum = Mix(checksum, Array.LastIndexOf(doubles, -0.0));
                checksum = Mix(checksum, Array.IndexOf(singles, -0.0f));
                checksum = Mix(checksum, Array.IndexOf(singles, float.NaN));
                checksum = Mix(checksum, new List<double>(doubles).Contains(double.NaN) ? 1 : 0);
                return checksum;
            }

            public static int Trace() => 0;
        }
        """;
}

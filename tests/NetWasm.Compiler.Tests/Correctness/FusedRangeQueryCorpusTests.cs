// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Queries over Enumerable.Range with a constant count and with an array's length. A rule takes the range's iterator out only
// after the filter's is gone, with no call left to inline for it. The levels are named, as None and O0 fuse nothing.
public sealed class FusedRangeQueryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FusedQueriesOverRangesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("FusedRangeQueries", "NetWasm.Correctness.FusedRangeQueries", Source, [.. Enumerable.Range(0, 9)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.FusedRangeQueries;

        public static class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = "";
                var text = input switch
                {
                    0 => FilteredRange(),
                    1 => EmptyRange(),
                    2 => PlacesOf([4, 0, 7, 1, 3, 3, 2, 9, 8, 6]),
                    3 => PlacesOf([]),
                    4 => PlacesOf([5]),
                    5 => PlacesOf(null),
                    6 => RangeThrows([1, 2, 3, 4, 5, 6]),
                    7 => RangeThrows([1, 2]),
                    _ => Summed(),
                };
                text += "|" + s_log;
                var sum = text.Length;
                foreach (var letter in text) sum = unchecked(sum * 31 + letter);
                return sum;
            }

            // A range of a constant length has one iterator, with no path for an empty one.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FilteredRange()
            {
                var text = "";
                foreach (var number in Enumerable.Range(3, 10).Where(static number => Seen(number) % 3 == 0)) text += number + ",";
                foreach (var number in Enumerable.Range(0, 1).Where(static number => Seen(number) == 0).Select(static number => Seen(number + 50))) text += number + ";";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string EmptyRange()
            {
                var text = "none";
                foreach (var number in Enumerable.Range(3, 0).Where(static number => Seen(number) % 3 == 0)) text += number + ",";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PlacesOf(int[] source)
            {
                var text = "";
                if (source is null) return "null";
                foreach (var place in Enumerable.Range(0, source.Length).Where(place => source[Seen(place)] > 1))
                {
                    text += place + ",";
                    if (place > 6) break;
                    source[^1] = -5;
                }
                return text;
            }

            // The lambda reads past the end of the array.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RangeThrows(int[] source)
            {
                var total = 0;
                try
                {
                    foreach (var place in Enumerable.Range(0, 6).Where(place => source[Seen(place)] != 100)) total += place;
                }
                catch (IndexOutOfRangeException)
                {
                    return "past the end after " + total;
                }
                return total.ToString();
            }

            private static int Seen(int number)
            {
                s_log += number + " ";
                return number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Summed()
            {
                var total = 0;
                foreach (var number in Enumerable.Range(0, 1000).Where(static number => number % 7 == 1)) total += number;
                foreach (var number in Enumerable.Range(int.MaxValue - 2, 3).Where(static number => number % 2 == 1)) total ^= number;
                return total.ToString();
            }
        }
        """;
}

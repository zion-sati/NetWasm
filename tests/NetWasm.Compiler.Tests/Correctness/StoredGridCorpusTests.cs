// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops around a loop that reads an array, where the outer loop changes which array that is: to one of another shape, to null
// and back. The inner loop reads the lengths of the array it runs over, never those of the last.
public sealed class StoredGridCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.StoredGrids;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var hash = 17;
                for (var limit = 0; limit <= 6; limit++)
                {
                    var bound = limit;
                    hash = unchecked(hash * 31 + Guard(() => input switch
                    {
                        0 => Each(Grids(5), bound),
                        1 => Each(Grids(2), bound),
                        2 => Swapped(Grids(5)[bound % 3], Grids(5)[1], bound),
                        3 => AfterTheLoop(Grids(5), bound),
                        4 => InTheCondition(Grids(5), bound),
                        5 => Argument(Grids(5)[0], Grids(5), bound),
                        6 => Cubes(bound),
                        7 => OnSomeTurns(Grids(5), bound),
                        8 => ThreeDeep(Grids(4), bound),
                        9 => OneElement(Rows(6), bound),
                        10 => OneElement(Rows(3), bound),
                        11 => OneElementOfAnArgument(Rows(6)[5], Rows(6), bound),
                        12 => Limits(Rows(4), bound),
                        13 => OneReference(Grids(5), Rows(6), bound),
                        _ => throw new ArgumentOutOfRangeException(nameof(input)),
                    }));
                }
                return hash;
            }

            // Grids of different shapes; the one at `missing` is null.
            private static int[][,] Grids(int missing)
            {
                var grids = new int[6][,];
                for (var at = 0; at < grids.Length; at++)
                {
                    if (at == missing) continue;
                    grids[at] = new int[7 - at, at + 2];
                    for (var row = 0; row < 7 - at; row++)
                        for (var column = 0; column < at + 2; column++) grids[at][row, column] = at * 100 + row * 10 + column;
                }
                return grids;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Each(int[][,] grids, int limit)
            {
                var sum = 0;
                for (var at = 0; at < grids.Length; at++)
                {
                    var grid = grids[at];
                    for (var row = 0; row < limit; row++) sum = unchecked(sum * 7 + grid[row, 1]);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Swapped(int[,] first, int[,] second, int limit)
            {
                var sum = 0;
                for (var turn = 0; turn < 5; turn++)
                {
                    for (var row = 0; row < limit; row++)
                    {
                        sum = unchecked(sum * 7 + first[row, 1] - second[row, 0]);
                        second[row, 0] = sum & 15;
                    }
                    (first, second) = (second, first);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AfterTheLoop(int[][,] grids, int limit)
            {
                var sum = 0;
                var grid = grids[0];
                for (var at = 1; at < grids.Length; at++)
                {
                    for (var row = 0; row < limit; row++) sum = unchecked(sum * 7 + grid[row, 1]);
                    grid = grids[at];
                }
                return sum + grid.Length;
            }

            // The outer loop's condition reads the array that its body changes, which is null at the end.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InTheCondition(int[][,] grids, int limit)
            {
                var (sum, at, grid) = (0, 0, grids[0]);
                while (grid[0, 0] < 100 * limit)
                {
                    for (var row = 0; row < 2; row++) sum = unchecked(sum * 7 + grid[row, 1]);
                    grid = grids[++at];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Argument(int[,] grid, int[][,] grids, int limit)
            {
                var sum = 0;
                for (var at = 1; at < grids.Length; at++)
                {
                    for (var row = 0; row < limit; row++) sum = unchecked(sum * 7 + grid[row, at & 1]);
                    grid = grids[at];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Cubes(int limit)
            {
                var sum = 0;
                for (var size = 1; size < 6; size++)
                {
                    var cube = new int[size, 2, size + 1];
                    for (var at = 0; at < limit; at++)
                    {
                        cube[at, 1, at + 1] = at * size + 1;
                        sum = unchecked(sum * 7 + cube[at, 1, at + 1] + cube.GetLength(2));
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OnSomeTurns(int[][,] grids, int limit)
            {
                int[,] grid = null;
                var sum = 0;
                for (var turn = limit == 6 ? 1 : 0; turn < 12; turn++)
                {
                    if (turn % 3 == 0) grid = grids[turn / 3];
                    for (var row = 0; row < limit; row++) sum = unchecked(sum * 7 + grid[row, turn & 1]);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ThreeDeep(int[][,] grids, int limit)
            {
                var sum = 0;
                for (var turn = 0; turn < 2; turn++)
                {
                    for (var at = turn; at < grids.Length; at++)
                    {
                        var grid = grids[at];
                        for (var row = 0; row < limit; row++)
                            for (var column = 0; column < 2; column++) sum = unchecked(sum * 7 + grid[row, column]);
                    }
                }
                return sum;
            }

            // Rows of 6, 5, ... 1 elements; the one at `missing` is null.
            private static int[][] Rows(int missing)
            {
                var rows = new int[6][];
                for (var at = 0; at < rows.Length; at++)
                {
                    if (at == missing) continue;
                    rows[at] = new int[6 - at];
                    for (var index = 0; index < 6 - at; index++) rows[at][index] = at * 10 + index;
                }
                return rows;
            }

            // The inner loop reads one element, at an index that is in bounds of some rows only, and another one changes it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneElement(int[][] rows, int index)
            {
                var sum = 0;
                for (var at = 0; at < rows.Length; at++)
                {
                    var row = rows[at];
                    for (var turn = 0; turn < 3; turn++)
                    {
                        sum = unchecked(sum * 7 + row[index]);
                        row[turn % row.Length] += turn;
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneElementOfAnArgument(int[] row, int[][] rows, int index)
            {
                var sum = 0;
                for (var at = rows.Length - 1; at >= 0; at--)
                {
                    for (var turn = 0; turn < 3; turn++) sum = unchecked(sum * 7 + row[index >> 1]);
                    row = rows[at];
                }
                return sum + row.Length;
            }

            // The element is the inner loop's own limit, and the loop may run no turn at all.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Limits(int[][] rows, int index)
            {
                var sum = 0;
                for (var at = 0; at < rows.Length; at++)
                {
                    var limits = rows[at];
                    if (limits == null) continue;
                    for (var turn = at * 10; turn <= limits[index % limits.Length]; turn++) sum = unchecked(sum * 7 + turn);
                    for (var turn = at * 10; turn <= limits[index]; turn++) sum = unchecked(sum * 7 + turn);
                }
                return sum;
            }

            // The element is an array itself.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneReference(int[][,] grids, int[][] rows, int index)
            {
                var (sum, lines) = (0, rows);
                for (var at = 0; at < 4; at++)
                {
                    for (var turn = 0; turn < 2; turn++) sum = unchecked(sum * 7 + lines[index][turn]);
                    lines = new int[6 - at][];
                    for (var line = 0; line < lines.Length; line++) lines[line] = rows[at];
                }
                return sum + grids.Length;
            }

            private static int Guard(Func<int> read)
            {
                try { return read(); }
                catch (NullReferenceException) { return -1; }
                catch (IndexOutOfRangeException) { return -2; }
            }

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void ALoopReadsTheShapeOfTheArrayItRunsOver() =>
        runner.Run(new(
            "StoredGridCorpus",
            "NetWasm.Correctness.StoredGrids",
            Source,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13])
        {
            Optimization = FinalWasmOptimization.O3,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });
}

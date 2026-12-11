// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops copied behind a test of the locals, arguments and this they never change (LoopInvariantSlotVersioner): a sparse
// product's arrays, a jagged product after a loop that stores, a span's target byte, a struct's fields, a node read on
// one iteration and a local stored past the loop, a comparer called through. Each also runs with one of them null,
// where NullReferenceException comes where desktop .NET throws it, after what the iterations before did, and with a
// loop that runs no iteration, which throws nothing; at every level, as desktop .NET runs them.
public sealed class LoopInvariantSlotNullCheckCompilationTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.Oz, FinalWasmOptimization.O3,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void NullSlotsThrowWhereDesktopDoes(FinalWasmOptimization optimization) =>
        runner.Run(new("LoopInvariantSlotNullCheck" + optimization, "LoopInvariantSlotNullCheck", Source,
            [0, 1, 2, 3, 5, 77, 255, -3, 40000])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace LoopInvariantSlotNullCheck;

        public sealed class Node
        {
            public int Value;

            public Node(int value) => Value = value;
        }

        public struct Tally
        {
            public int Total;
            public int Count;

            // this is an address the loop never changes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public void AddAll(int[] values, int count)
            {
                for (var i = 0; i < count; i++)
                {
                    Total += values[i];
                    Count++;
                }
            }
        }

        public static class EntryPoint
        {
            public static int RunDesktop(int input) => Run(input);
            public static int Trace() => 0;

            private static int s_steps;

            // SciMark's sparse product: every array is an argument the nest never stores.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Sparse(double[] y, double[] val, int[] row, int[] col, double[] x, int reps)
            {
                var m = row.Length - 1;
                for (var rep = 0; rep < reps; rep++)
                {
                    for (var r = 0; r < m; r++)
                    {
                        var sum = 0.0;
                        var from = row[r];
                        var to = row[r + 1];
                        for (var i = from; i < to; i++) sum += x[col[i]] * val[i];
                        y[r] = sum;
                    }
                }
            }

            // A jagged product after a setup loop that stores, so a failed test cannot start the method over.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Product(int[][] a, int[][] b, int[][] c, int n)
            {
                for (var i = 0; i < n; i++)
                {
                    for (var j = 0; j < n; j++)
                    {
                        a[i][j] = i + j;
                        b[i][j] = i - j;
                        c[i][j] = 0;
                    }
                }
                for (var j = 0; j < n; j++)
                {
                    for (var k = 0; k < n; k++)
                    {
                        for (var l = 0; l < n; l++) c[j][k] += a[j][l] * b[l][k];
                    }
                }
                var hash = 0;
                for (var j = 0; j < n; j++)
                {
                    for (var k = 0; k < n; k++) hash = hash * 31 + c[j][k];
                }
                return hash;
            }

            // IndexerBench's SameIndex2: b is an address the loop writes through on every iteration.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int SameIndex(Span<byte> data, ref byte b, int start, int end)
            {
                byte x = 0;
                byte y = 0;
                for (var i = start; i < end; i++)
                {
                    x ^= data[i];
                    b = 1;
                    y ^= data[i];
                    s_steps++;
                }
                return x + y * 256;
            }

            // A node read where the loop reaches it, and a local stored again past the loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Sometimes(Node? node, int n, int at)
            {
                var current = node;
                var total = 0;
                for (var i = 0; i < n; i++)
                {
                    s_steps++;
                    total = total * 3 + i;
                    if (i == at) total += current!.Value;
                }
                current = new Node(total);
                for (var i = 0; i < n; i++) total += current.Value & 7;
                return total;
            }

            // A comparer the loop calls through.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Smallest(int[] values, IComparer<int> comparer)
            {
                var best = values[0];
                for (var i = 1; i < values.Length; i++)
                {
                    if (comparer.Compare(values[i], best) < 0) best = values[i];
                }
                return best;
            }

            private static int Hash(int hash, double[] values)
            {
                foreach (var value in values) hash = hash * 31 + (int)(value * 4);
                return hash;
            }

            public static int Run(int input)
            {
                s_steps = 0;
                var hash = 17;

                // Rows 0 and 2 are empty; the rest hold two or three entries.
                var n = 6 + (input & 3);
                var row = new int[n + 1];
                var entries = new List<int>();
                for (var r = 0; r < n; r++)
                {
                    row[r] = entries.Count;
                    if (r is 0 or 2) continue;
                    for (var e = 0; e < 2 + (r + input) % 2; e++) entries.Add((r * 7 + e * 3 + input) % n);
                }
                row[n] = entries.Count;
                var col = entries.ToArray();
                var val = new double[col.Length];
                for (var i = 0; i < val.Length; i++) val[i] = (i * 13 + input) % 9 - 4;
                var x = new double[n];
                for (var i = 0; i < n; i++) x[i] = (i * 5 + input) % 7 + 0.5;
                var y = new double[n];
                Sparse(y, val, row, col, x, 2);
                hash = Hash(hash, y);
                // With no entries the product never reads x.
                var empty = new int[n + 1];
                var y2 = new double[n];
                Sparse(y2, val, empty, col, null!, 1);
                hash = Hash(hash, y2);
                // Row 0 is empty, so y[0] is written before row 1 reads the missing x.
                var y3 = new double[n];
                y3[0] = 9;
                try
                {
                    Sparse(y3, val, row, col, null!, 1);
                    hash = hash * 31 + 1;
                }
                catch (NullReferenceException)
                {
                    hash = Hash(hash * 31 + 2, y3);
                }

                var size = 3 + (input & 3);
                int[][] Square()
                {
                    var rows = new int[size][];
                    for (var i = 0; i < size; i++) rows[i] = new int[size];
                    return rows;
                }
                var a = Square();
                var b = Square();
                var c = Square();
                hash = hash * 31 + Product(a, b, c, size);
                // The setup loop writes a[0][0] before it reaches the missing b.
                var a2 = Square();
                a2[0][0] = 99;
                try
                {
                    hash = hash * 31 + Product(a2, null!, c, size);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + a2[0][0] + 1000;
                }
                hash = hash * 31 + Product(a, b, c, 0);

                var data = new byte[16 + (input & 15)];
                for (var i = 0; i < data.Length; i++) data[i] = (byte)(i * 29 + input);
                byte target = 0;
                hash = hash * 31 + SameIndex(data, ref target, 1, data.Length) + target;
                hash = hash * 31 + SameIndex(data, ref Unsafe.NullRef<byte>(), 3, 3);
                var before = s_steps;
                try
                {
                    hash = hash * 31 + SameIndex(data, ref Unsafe.NullRef<byte>(), 2, 6);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + s_steps - before + 500;
                }

                var values = new int[8];
                for (var i = 0; i < values.Length; i++) values[i] = (i * 37 + input) % 23 - 11;
                var tally = new Tally();
                tally.AddAll(values, 5 + (input & 3));
                hash = hash * 31 + tally.Total * 16 + tally.Count;
                Unsafe.NullRef<Tally>().AddAll(values, 0);
                try
                {
                    Unsafe.NullRef<Tally>().AddAll(values, 3);
                    hash = hash * 31 + 1;
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + 2;
                }

                hash = hash * 31 + Sometimes(new Node(input), 6, 2);
                hash = hash * 31 + Sometimes(null, 4, 9);
                before = s_steps;
                try
                {
                    hash = hash * 31 + Sometimes(null, 6, 3);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + s_steps - before + 700;
                }

                hash = hash * 31 + Smallest(values, Comparer<int>.Default);
                hash = hash * 31 + Smallest([input], null!);
                try
                {
                    hash = hash * 31 + Smallest(values, null!);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + 3;
                }
                return hash;
            }
        }
        """;
}

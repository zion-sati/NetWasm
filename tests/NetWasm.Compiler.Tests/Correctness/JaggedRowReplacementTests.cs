// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A row of a jagged array read twice in one block, x[i] in `t = x[i][j]; ...; x[i][j] = t`, is checked once only while
// it is the same reference. Each case replaces the row between the two accesses, or holds an older row on the stack
// across a replacement: through another slot, an object[] view, an inlined generic store, a ref to the element, a call,
// Interlocked.Exchange, a store to the index or to the array slot mid-expression, through an address-taken array slot
// and by a class constructor a static read runs; and the rows of a Node[] read for a field or a call. Input 0 replaces a row with one of the same length, 1 with
// a shorter one and 2 with null; desktop .NET says what each returns or throws.
public sealed class JaggedRowReplacementTests(CorrectnessTestRunner runner)
{
    private const string Namespace = "NetWasm.Correctness.JaggedRowReplacement";

    public static TheoryData<string, FinalWasmOptimization> Cells
    {
        get
        {
            var cells = new TheoryData<string, FinalWasmOptimization>();
            foreach (var replacement in Replacements)
            {
                foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                    FinalWasmOptimization.Oz, FinalWasmOptimization.O3])
                {
                    cells.Add(replacement.Name, optimization);
                }
            }
            return cells;
        }
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void ARowReplacedBetweenAccessesIsCheckedAgain(string name, FinalWasmOptimization optimization)
    {
        var replacement = Replacements.Single(replacement => replacement.Name == name);
        runner.Run(new("JaggedRow" + name, Namespace, Program(replacement), [0, 1, 2])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });
    }

    [Fact]
    public void CaseNamesAreDistinct() =>
        Assert.Equal(Replacements.Length, Replacements.Select(static replacement => replacement.Name).Distinct().Count());

    // Setup runs in Run after x (three rows of four), other (the same), row (by input: four long, two long or null),
    // nodes (two Nodes) and node (by input: a Node, a Node or null); Body is the case.
    private sealed record Replacement(string Name, string Setup, string Body);

    // An older, shorter (or null) row stays on the stack while x[i] gets a longer one.
    private const string OldRowIsShort = "row = new int[4]; x[1] = input == 1 ? new int[2] : input == 2 ? null! : new int[4];";

    private static readonly Replacement[] Replacements =
    [
        new("AliasSlot", "", "var t = x[i][j]; var y = x; y[i] = row; x[i][j] = t + 5; return x[i][j] + x[i].Length;"),
        new("ObjectArrayView", "", "var t = x[i][j]; object[] o = x; o[i] = row; x[i][j] = t + 5; return x[i][j] + x[i].Length;"),
        new("InlinedGenericStore", "", "var t = x[i][j]; Set(x, i, row); x[i][j] = t + 5; return x[i][j] + x[i].Length;"),
        new("RefToElement", "", "var t = x[i][j]; ref int[] r = ref x[i]; r = row; x[i][j] = t + 5; return x[i][j] + x[i].Length;"),
        new("Call", "", "var t = x[i][j]; Replace(x, i, row); x[i][j] = t + 5; return x[i][j] + x[i].Length;"),
        new("InterlockedExchange", "",
            "var t = x[i][j]; System.Threading.Interlocked.Exchange(ref x[i], row); x[i][j] = t + 5; return x[i][j] + x[i].Length;"),
        new("SwapAfterRowReplaced", "if (input != 0) x[2] = input == 1 ? new int[1] : null!;",
            "var t = x[i][j]; x[i][j] = x[j][i]; x[j][i] = t; return x[i][j] * 10 + x[j][i] + x[i].Length;"),
        new("OlderRowOnTheStack", OldRowIsShort, "x[i][j] = (x[i] = row).Length + x[i][j]; return x[i][j];"),
        new("IndexStoredMidExpression", OldRowIsShort, "x[i][j] = x[i = k][j] + 1; return x[k][j];"),
        new("ArrayStoredMidExpression", OldRowIsShort, "x[i][j] = (x = other)[i][j] + 1; return x[i][j];"),
        new("AddressTakenArraySlot", "other[1] = row;",
            "ref int[][] rx = ref x; var t = x[i][j]; rx = other; x[i][j] = t + 5; return x[i][j] + x[i].Length;"),
        new("FieldOfARow", "", "var a = nodes[i].A; object[] o = nodes; o[i] = node; return a + nodes[i].B;"),
        new("CallOnARow", "", "var a = nodes[i].Get(); object[] o = nodes; o[i] = node; return a + nodes[i].Get();"),
        new("ClassConstructor", "Shared.Rows = x; Shared.Row = row;",
            "var t = x[i][j]; var v = Replacer.Value; x[i][j] = t + v; return x[i][j] + x[i].Length;"),
    ];

    private static string Program(Replacement replacement) => $$"""
        using System.Runtime.CompilerServices;

        namespace {{Namespace}};

        public sealed class Node
        {
            public int A;
            public int B;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Get() => A + B;
        }

        public static class Shared
        {
            public static int[][] Rows = null!;
            public static int[] Row = null!;
        }

        // Its constructor runs at the first read of Value (no beforefieldinit) and replaces a row of Shared.Rows.
        public static class Replacer
        {
            public static readonly int Value;

            static Replacer()
            {
                Shared.Rows[1] = Shared.Row;
                Value = 5;
            }
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                var x = new int[3][];
                var other = new int[3][];
                for (var r = 0; r < 3; r++)
                {
                    x[r] = new int[4];
                    other[r] = new int[4];
                    x[r][r] = r + 1;
                }
                int[] row = input == 0 ? new int[4] : input == 1 ? new int[2] : null!;
                var nodes = new[] { new Node { A = 1, B = 2 }, new Node { A = 3, B = 4 } };
                Node node = input == 2 ? null! : new Node { A = 5, B = 6 };
                {{replacement.Setup}}
                try
                {
                    return Case(x, other, row, nodes, node, 1, 2, 0);
                }
                catch (System.IndexOutOfRangeException)
                {
                    return -1;
                }
                catch (System.NullReferenceException)
                {
                    return -2;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Case(int[][] x, int[][] other, int[] row, Node[] nodes, Node node, int i, int j, int k)
            {
                {{replacement.Body}}
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void Set<T>(T[] array, int at, T value) => array[at] = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Replace(int[][] array, int at, int[] value) => array[at] = value;
        }
        """;
}

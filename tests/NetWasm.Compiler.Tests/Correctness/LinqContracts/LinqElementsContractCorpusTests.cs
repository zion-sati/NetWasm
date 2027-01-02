// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Elements of each width, sign and layout through the same queries: narrow values are cut where the lambda cuts them,
// structs are copied, references survive lambdas that allocate, and floating point keeps its bits.
public sealed class LinqElementsContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AnElementOfEachTypeArrivesUnchanged() => runner.Run(LinqContractFixture.Create("Elements", Cases()));

    // Text is the type; the rest reads or makes a value of it.
    private sealed record Element(string Type, string Data, string Test, string Map, string Read);

    private static readonly Element[] Elements =
    [
        new("bool", "true, false, true", "x", "!x", "x ? 1 : 0"),
        new("byte", "1, 200, 255", "x > 100", "(byte)(x * 3)", "x"),
        new("sbyte", "1, -100, 127", "x < 0 || x == 127", "(sbyte)(x * 3)", "x"),
        new("short", "1, -30000, 32767", "x != 1", "(short)(x * 3)", "x"),
        new("ushort", "1, 65535, 40000", "x > 100", "(ushort)(x * 3)", "x"),
        new("char", "'a', '\\uffff', 'b'", "x != 'a'", "(char)(x + 1)", "x"),
        new("int", "1, -2, int.MinValue", "x < 0", "unchecked(x * 3)", "x"),
        new("uint", "1, 4000000000, 2", "x > 1", "unchecked(x * 3)", "x"),
        new("long", "1, long.MinValue, 1L << 40", "x != 1", "unchecked(x * 3)", "x"),
        new("ulong", "1, ulong.MaxValue, 2", "x > 1", "unchecked(x * 3)", "unchecked((long)x)"),
        new("float", "1.5f, -0f, float.NaN", "!(x > 1)", "x * 3", "BitConverter.SingleToInt32Bits(x)"),
        new("double", "1.5, -0d, 1e300", "!(x == 1.5)", "x * 3", "BitConverter.DoubleToInt64Bits(x)"),
        new("decimal", "1.5m, -2m, 3.25m", "x != 1.5m", "x * 3", "(long)(x * 100)"),
        new("Small", "Small.One, Small.Top, (Small)7", "x != Small.One", "(Small)((int)x * 3)", "(long)x"),
        new("Large", "Large.One, Large.Top", "x != Large.One", "(Large)((ulong)x >> 1)", "unchecked((long)x)"),
        new("int?", "1, null, -5", "x is not 1", "x * 3", "x ?? long.MinValue"),
        new("Wide", "new Wide(1, 2, 3), new Wide(4, 5, 6)", "x.B > 1", "new Wide(x.C, x.A, x.B)", "x.A * 10000 + x.B * 100 + x.C"),
        new("Named", "new Named(\"a\", 1), new Named(null, 2), new Named(\"bcd\", 3)", "x.Id > 1", "new Named(x.Text + \"!\", x.Id * 2)", "x.Id * 100 + (x.Text?.Length ?? 9)"),
        new("string", "\"a\", null, \"bcd\"", "x != \"a\"", "x + new string('!', 2)", "x?.Length ?? 9"),
        new("Node", "new Node(1), new Node(2), new Node(3)", "new Node(x.Value).Value > 1", "new Node(x.Value * 3)", "x.Value"),
        new("(int, string)", "(1, \"a\"), (2, \"bc\")", "x.Item1 > 0", "(x.Item1 * 3, x.Item2 + \"!\")", "x.Item1 * 100 + x.Item2.Length"),
    ];

    private static string Cases()
    {
        var cases = Elements.Select(static (element, number) =>
        {
            var (type, data, test, map, read) = element;
            var name = new string([.. type.Where(char.IsLetter)]) + (type.EndsWith('?') ? "OrNull" : "");
            return $$"""
                    private static readonly {{type}}[] s_{{number}} = [{{data}}];
                    private static long Read{{number}}({{type}} x) => {{read}};
                    private static IEnumerable<{{type}}> Each{{number}}({{type}}[] source) { foreach (var x in source) yield return {{map}}; }

                    public static void {{name}}Array()
                    {
                        foreach (var x in s_{{number}}.Where(x => {{test}})) Log.Body(Read{{number}}(x));
                        foreach (var x in s_{{number}}.Select(x => {{map}})) Log.Body(Read{{number}}(x));
                        foreach (var x in s_{{number}}.Where(x => {{test}}).Select(x => {{map}})) Log.Body(Read{{number}}(x));
                    }

                    public static void {{name}}List()
                    {
                        var list = new List<{{type}}>(s_{{number}});
                        foreach (var x in list.Where(x => {{test}})) Log.Body(Read{{number}}(x));
                        foreach (var x in list.Select(x => {{map}})) Log.Body(Read{{number}}(x));
                        foreach (var x in list.Select(x => {{map}}).Where(x => {{test}})) Log.Body(Read{{number}}(x));
                    }

                    public static void {{name}}Iterator()
                    {
                        foreach (var x in Each{{number}}(s_{{number}})) Log.Body(Read{{number}}(x));
                        foreach (var x in Each{{number}}(s_{{number}}).Where(x => {{test}})) Log.Body(Read{{number}}(x));
                    }

                    public static void {{name}}Ends()
                    {
                        Log.Result(Read{{number}}(s_{{number}}.First(x => {{test}})));
                        Log.Result(Read{{number}}(s_{{number}}.Where(x => {{test}}).First()));
                        Log.Result(Read{{number}}(s_{{number}}.Select(x => {{map}}).First()));
                        Log.Result(s_{{number}}.Any(x => {{test}}));
                        Log.Result(s_{{number}}.Count(x => {{test}}));
                        Log.Result(s_{{number}}.Where(x => {{test}}).Count());
                        Log.Result(s_{{number}}.Sum(x => unchecked((int)Read{{number}}(x)) >> 4));
                        foreach (var x in s_{{number}}.Select(x => {{map}}).ToArray()) Log.Result(Read{{number}}(x));
                        foreach (var x in s_{{number}}.Where(x => {{test}}).Select(x => {{map}}).ToArray()) Log.Result(Read{{number}}(x));
                        foreach (var x in new List<{{type}}>(s_{{number}}).Select(x => {{map}}).ToArray()) Log.Result(Read{{number}}(x));
                    }
                """;
        });
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Elements;

            public enum Small : byte { One = 1, Top = 255 }
            public enum Large : ulong { One = 1, Top = ulong.MaxValue }

            public struct Wide(long a, long b, long c)
            {
                public long A = a, B = b, C = c;
            }

            public struct Named(string text, int id)
            {
                public string Text = text;
                public int Id = id;
            }

            public sealed class Node(int value)
            {
                public readonly int Value = value;
            }

            public static class Cases
            {
            {{string.Join("\n\n", cases)}}

                public static void ALambdaChangesOnlyItsCopy()
                {
                    Wide[] source = [new(1, 2, 3), new(4, 5, 6)];
                    foreach (var x in source.Where(x => { x.A += 10; return x.A > 11; })) Log.Body(x.A);
                    foreach (var x in source.Select(x => { x.B = 0; return x; })) Log.Body(x.A * 100 + x.B);
                    Log.Result(source[1].A * 100 + source[1].B);
                }

                public static void ABodyChangesOnlyItsCopy()
                {
                    Wide[] source = [new(1, 2, 3), new(4, 5, 6)];
                    foreach (var x in source.Where(x => x.A > 0)) { var copy = x; copy.C = 50; Log.Body(copy.C + x.C); }
                    Log.Result(source.Sum(x => x.C));
                }

                public static void AnElementOutlivesItsSource()
                {
                    Node first = null;
                    foreach (var x in Enumerable.Range(0, 200).Select(x => new Node(x)).Where(x => new Node(x.Value).Value % 50 == 0))
                    {
                        first ??= x;
                        Log.Body(x.Value + first.Value);
                    }
                }

                public static void ADoubleOfAnInt()
                {
                    foreach (var x in new[] { 1, 2 }.Select(x => x / 4d)) Log.Body(BitConverter.DoubleToInt64Bits(x));
                    foreach (var x in new[] { 1.5, 2.9 }.Select(x => (int)x)) Log.Body(x);
                    foreach (var x in new[] { 1.5, 2.9 }.Select(x => (byte)(x * 100))) Log.Body(x);
                }
            }
            """;
    }
}

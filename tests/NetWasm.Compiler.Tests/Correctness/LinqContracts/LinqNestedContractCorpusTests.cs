// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// SelectMany: when each inner sequence is made, read and disposed; empty and null ones; the overloads with the index and
// with a second lambda; a way out in the middle of an inner sequence; and a fault in the outer one, the inner one or either
// lambda.
public sealed class LinqNestedContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void EachInnerSequenceIsMadeReadAndClosedAsOnDesktop() => runner.Run(LinqContractFixture.Create("Nested", Cases()));

    private static string Cases()
    {
        LinqPart[] inners =
        [
            new("Array", "new[] { x, Ask.Triple(x) }"),
            new("List", "new List<int> { x, Ask.Triple(x) }"),
            new("Tracked", "new Tracked(x, Ask.Triple(x))"),
            new("Guarded", "Iterate.Guarded([x, Ask.Triple(x)])"),
            new("Query", "new Tracked(x, 4).Where(y => Ask.Odd(y))"),
            new("Empty", "Array.Empty<int>()"),
            new("SomeEmpty", "Ask.Odd(x) ? new[] { x } : Array.Empty<int>()"),
            new("SomeNull", "x < 7 ? new[] { x } : null"),
        ];
        var queries =
            from source in LinqParts.Sources
            from inner in inners
            from end in LinqParts.Ends
            select $$"""
                    public static void {{source.Name}}Of{{inner.Name}}{{end.Name}}()
                    {
                        int[] data = [2, 5, 7];
                        {{end.Put($"{source.Text}.SelectMany(x => {inner.Text})")}}
                    }
                """;
        var bodies =
            from inner in inners
            from body in (LinqPart[])
            [
                new("Break", "if (x == 5) break;"),
                new("Return", "if (x == 5) return;"),
                new("Throw", "if (x == 5) throw new Stop(5);"),
            ]
            select $$"""
                    public static void {{inner.Name}}{{body.Name}}()
                    {
                        foreach (var x in new Tracked(2, 5, 7).SelectMany(x => {{inner.Text}})) { {{body.Text}} Log.Body(x); }
                    }
                """;
        var faults =
            from fault in (string[])["GetEnumerator = 0", "MoveNext = 1", "Current = 1", "Dispose = 0"]
            let name = fault.Replace(" = ", "At", StringComparison.Ordinal)
            from end in LinqParts.Ends
            select $$"""
                    public static void Outer{{name}}{{end.Name}}()
                    {
                        {{end.Put($$"""new Tracked(new Faults { {{fault}} }, 1, 2).SelectMany(x => new Tracked(x, Ask.Triple(x)))""")}}
                    }
                    public static void Inner{{name}}{{end.Name}}()
                    {
                        {{end.Put($$"""new Tracked(1, 2).SelectMany(x => new Tracked(new Faults { {{fault}} }, x, Ask.Triple(x)))""")}}
                    }
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Nested;

            public static class Cases
            {
            {{string.Join("\n", queries)}}
            {{string.Join("\n", bodies)}}
            {{string.Join("\n", faults)}}

                public static void WithTheIndex()
                {
                    foreach (var x in new Tracked(5, 6).SelectMany((x, index) => new Tracked(x, index))) Log.Body(x);
                }

                public static void WithAResult()
                {
                    foreach (var x in new Tracked(5, 6).SelectMany(x => new Tracked(x, 1), (x, y) => Ask.Triple(x) * 100 + Ask.Next(y))) Log.Body(x);
                }

                public static void WithTheIndexAndAResult()
                {
                    foreach (var x in new Tracked(5, 6).SelectMany((x, index) => Iterate.Guarded([index, x]), (x, y) => x * 100 + y)) Log.Body(x);
                }

                public static void TwoFromClauses()
                {
                    var query = from x in new Tracked(1, 2, 3) where Ask.Odd(x) from y in Iterate.Plain([4, 5]) where Ask.Above(y, x + 2) select x * 10 + y;
                    foreach (var x in query) Log.Body(x);
                }

                public static void ThreeLevels()
                {
                    var query = new Tracked(1, 2).SelectMany(x => new Tracked(x, 3).SelectMany(y => new[] { y, x * 10 + y }));
                    foreach (var x in query) Log.Body(x);
                }

                public static void TheCollectionLambdaThrows()
                {
                    foreach (var x in new Tracked(1, 2).SelectMany(x => x == 1 ? new Tracked(x) : throw new Stop(6))) Log.Body(x);
                }

                public static void TheResultLambdaThrows()
                {
                    foreach (var x in new Tracked(1, 2).SelectMany(x => new Tracked(x, 3), (x, y) => x == 1 ? y : throw new Stop(7))) Log.Body(x);
                }

                public static void InnerAndOuterDisposalBothThrow()
                {
                    foreach (var x in new Tracked(new Faults { Dispose = 0 }, 1).SelectMany(x => new Tracked(new Faults { Dispose = 0 }, x))) { Log.Body(x); break; }
                }

                public static void EachInnerListIsReadWhenItsTurnComes()
                {
                    List<int> late = [1];
                    foreach (var x in new Tracked(0, 1).SelectMany(x => x == 0 ? new List<int> { 7 } : late)) { Log.Body(x); if (x == 7) late.Add(2); }
                }

                public static void UsedTwice()
                {
                    var query = new Tracked(1, 2).SelectMany(x => new Tracked(x, Ask.Triple(x)));
                    foreach (var x in query) { Log.Body(x); if (x == 3) break; }
                    Log.Result(query.ToList());
                    Log.Result(query.Count());
                }
            }
            """;
    }
}

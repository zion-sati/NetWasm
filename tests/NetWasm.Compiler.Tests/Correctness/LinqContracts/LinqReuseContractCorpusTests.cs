// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// One query used more than once: after it ended, was left early or threw, inside its own loop, and through two enumerators
// that take turns. Each use starts over and keeps its own place, over each source and chain.
public sealed class LinqReuseContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AQueryUsedAgainStartsOver() => runner.Run(LinqContractFixture.Create("Reuse", Cases()));

    private static readonly LinqPart[] Uses =
    [
        new("Twice", "foreach (var x in query) Log.Body(x); foreach (var x in query) Log.Body(x);"),
        new("AfterBreak", "foreach (var x in query) { Log.Body(x); break; } foreach (var x in query) Log.Body(x);"),
        new("AfterThrow", "try { foreach (var x in query) throw new Stop(1); } catch (Stop stop) { Log.Raised(stop); } foreach (var x in query) Log.Body(x);"),
        new("Nested", "foreach (var x in query) foreach (var y in query) Log.Body(x * 1000L + y);"),
        new("EndsInItsLoop", "foreach (var x in query) { Log.Body(x); Log.Result(query.Count()); Log.Result(query.Any()); Log.Result(query.First()); }"),
        new("EndAfterEnd", "Log.Result(query.Sum()); Log.Result(query.ToArray()); Log.Result(query.First()); Log.Result(query.Sum());"),
        new("InTurns", """
            using var first = query.GetEnumerator();
                    using var second = query.GetEnumerator();
                    Log.Result(ReferenceEquals(first, second));
                    while (first.MoveNext())
                    {
                        Log.Body(first.Current);
                        if (second.MoveNext()) Log.Body(second.Current);
                        if (second.MoveNext()) Log.Body(second.Current);
                    }
            """),
        new("AnEnumeratorBeforeTheLoop", """
            var early = query.GetEnumerator();
                    Log.Result(early.MoveNext());
                    foreach (var x in query) Log.Body(x);
                    Log.Body(early.Current);
                    while (early.MoveNext()) Log.Body(early.Current);
                    early.Dispose();
                    foreach (var x in query) Log.Body(x);
            """),
    ];

    private static string Cases()
    {
        var uses =
            from source in LinqParts.Sources
            from chain in LinqParts.Chains
            from use in Uses
            where chain.Name.Length > 0 || source.Name is "Plain" or "Guarded"
            select $$"""
                    public static void {{source.Name}}{{chain.Name}}{{use.Name}}()
                    {
                        int[] data = [2, 5, 7, 3];
                        var limit = 4;
                        var query = {{chain.Put(source.Text)}};
                        Log.Made();
                        {{use.Text}}
                    }
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Reuse;

            public static class Cases
            {
            {{string.Join("\n", uses)}}

                // The query is made anew each time around, so no pass sees what an earlier one left.
                public static void MadeInsideALoop()
                {
                    for (var pass = 0; pass < 3; pass++)
                    {
                        foreach (var x in new Tracked(1, 2, 3).Where(x => Ask.Above(x, pass)).Select(x => Ask.Triple(x))) Log.Body(x);
                        foreach (var x in Iterate.Plain([4, pass])) { Log.Body(x); if (pass == 1) break; }
                    }
                }

                public static void AnIteratorLeavesItsArgumentsAsGiven()
                {
                    var query = CountDown(3);
                    foreach (var x in query) Log.Body(x);
                    foreach (var x in query) Log.Body(x);
                }

                private static IEnumerable<int> CountDown(int from)
                {
                    while (from > 0) yield return from--;
                }

                public static void ALongerChainOverTheSameQuery()
                {
                    var odd = new Tracked(1, 2, 3, 5).Where(x => Ask.Odd(x));
                    var tripled = odd.Select(x => Ask.Triple(x));
                    var next = odd.Select(x => Ask.Next(x));
                    foreach (var x in tripled) Log.Body(x);
                    foreach (var x in next) Log.Body(x);
                    foreach (var x in odd) Log.Body(x);
                }
            }
            """;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Ways out of a query before its end: the loop body breaks, returns, continues, jumps out of two loops or throws, and a
// lambda, the source or its disposal throws. What was open is disposed, inner first, and the same exception arrives, over
// each source and chain and at each end that runs the lambda.
public sealed class LinqExitsContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void LeavingAQueryEarlyCleansUpAsDesktopDoes() => runner.Run(LinqContractFixture.Create("Exits", Cases()));

    private static readonly LinqPart[] Bodies =
    [
        new("Break", "if (x > 6) break;"),
        new("Return", "if (x > 6) return;"),
        new("Continue", "if (x > 6) continue;"),
        new("Throw", "if (x > 6) throw new Stop(5);"),
        new("Caught", "try { if (x > 6) throw new Stop(6); } catch (Stop stop) { Log.Raised(stop); } finally { Log.Add(On.Finally, x); }"),
        new("BreakInFinally", "try { if (x > 6) break; } finally { Log.Add(On.Finally, x); }"),
    ];

    private static string Cases()
    {
        const string data = "int[] data = [2, 5, 4, 7, 9, 3, 8];";
        var chains = LinqParts.Chains.Where(static chain => !chain.Text.Contains("limit", StringComparison.Ordinal)).ToArray();
        var bodies =
            from source in LinqParts.Sources
            from chain in chains
            from body in Bodies
            select $$"""
                    public static void {{source.Name}}{{chain.Name}}{{body.Name}}()
                    {
                        {{data}}
                        foreach (var x in {{chain.Put(source.Text)}}) { {{body.Text}} Log.Body(x); }
                        Log.Result(1);
                    }
                """;
        var lambdas =
            from source in LinqParts.Sources
            from end in LinqParts.Ends
            from chain in (LinqPart[])
            [
                new("PredicateThrows", "{0}.Where(x => Ask.Odd(x) && (x < 7 || Fail(7))).Select(x => Ask.Triple(x))"),
                new("SelectorThrows", "{0}.Where(x => Ask.Odd(x)).Select(x => x < 7 ? Ask.Triple(x) : throw new Stop(8))"),
            ]
            select $$"""
                    public static void {{source.Name}}{{chain.Name}}{{end.Name}}()
                    {
                        {{data}}
                        {{end.Put(chain.Put(source.Text))}}
                    }
                """;
        var faults =
            from fault in (string[])["GetEnumerator = 0", "MoveNext = 0", "MoveNext = 3", "Current = 0", "Current = 3", "Dispose = 0"]
            from chain in chains
            from end in LinqParts.Ends
            select $$"""
                    public static void {{fault.Replace(" = ", "At", StringComparison.Ordinal)}}{{chain.Name}}{{end.Name}}()
                    {
                        {{data}}
                        {{end.Put(chain.Put($$"""new Tracked(new Faults { {{fault}} }, data)"""))}}
                    }
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Exits;

            public static class Cases
            {
                private static bool Fail(int reason) => throw new Stop(reason);

            {{string.Join("\n", bodies)}}
            {{string.Join("\n", lambdas)}}
            {{string.Join("\n", faults)}}

                // The body's exception is lost to the disposal's, as in any finally that throws.
                public static void DisposeThrowsOverTheBodysException()
                {
                    foreach (var x in new Tracked(new Faults { Dispose = 0 }, 1, 3).Where(x => Ask.Odd(x))) throw new Stop(9);
                }

                public static void NestedLoopsLeftTogether()
                {
                    foreach (var x in new Tracked(1, 2, 3).Where(x => Ask.Odd(x)))
                    {
                        foreach (var y in new Tracked(4, 5, 6).Select(y => Ask.Triple(y)))
                        {
                            Log.Body(x * 100 + y);
                            if (x == 3 && y == 15) goto Out;
                        }
                    }
                    Log.Step(1);
                Out:
                    Log.Step(2);
                }

                public static void InnerLoopThrowsThroughTheOuter()
                {
                    foreach (var x in new Tracked(1, 3).Where(x => Ask.Odd(x)))
                    {
                        foreach (var y in Iterate.Guarded([4, 5]).Select(y => Ask.Triple(y)))
                        {
                            Log.Body(x * 100 + y);
                            if (y == 15) throw new Stop(10);
                        }
                    }
                }

                public static void AFilterRunsBeforeTheDisposal()
                {
                    try
                    {
                        foreach (var x in new Tracked(1, 3).Where(x => Ask.Odd(x))) throw new Stop(11);
                    }
                    catch (Stop stop) when (Noted(stop))
                    {
                        Log.Raised(stop);
                    }
                }

                private static bool Noted(Stop stop)
                {
                    Log.Step(stop.Reason);
                    return true;
                }

                public static void AThrowInACalleeOfTheBody()
                {
                    try
                    {
                        foreach (var x in new Tracked(1, 3).Where(x => Ask.Odd(x)).Select(x => Ask.Triple(x))) Thrower(x);
                    }
                    finally
                    {
                        Log.Add(On.Finally, 1);
                    }
                }

                private static void Thrower(int value)
                {
                    Log.Body(value);
                    if (value == 9) throw new Stop(12);
                }

                public static void AReturnedValueIsReadBeforeTheDisposal() => Log.Result(FirstOver(new Tracked(1, 3, 5), 2));

                private static int FirstOver(Tracked source, int limit)
                {
                    foreach (var x in source.Where(x => Ask.Above(x, limit))) return x * 10;
                    return -1;
                }
            }
            """;
    }
}

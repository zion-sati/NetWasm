// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// What a query reads while and after things change: a list changed by the loop body or by a lambda, an array element
// written, a captured variable or the source variable assigned after the query is made.
public sealed class LinqMutationContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AQueryReadsWhatIsThereWhenItRuns() => runner.Run(LinqContractFixture.Create("Mutation", Cases()));

    private static string Cases()
    {
        var bodies =
            from chain in LinqParts.Chains
            from change in (LinqPart[])
            [
                // Skip and Take over a list read it by index and find no change, so without the bound they never end.
                new("Adds", "if (x > 6 && list.Count < 8) list.Add(11);"),
                new("AddsThenBreaks", "if (x > 6) { list.Add(11); break; }"),
                new("RemovesTheLast", "if (list.Count == 5) list.RemoveAt(4);"),
                new("SetsAnElement", "list[4] = 13;"),
                new("Clears", "list.Clear();"),
                new("AssignsTheVariables", "list = [1]; limit = 100;"),
            ]
            select $$"""
                    public static void ListBody{{change.Name}}{{chain.Name}}()
                    {
                        List<int> list = [2, 5, 7, 9, 3];
                        var limit = 4;
                        foreach (var x in {{chain.Put("list")}}) { Log.Body(x); {{change.Text}} }
                        Log.Result(list.Count);
                    }
                """;
        var lambdas =
            from end in LinqParts.Ends
            from chain in (LinqPart[])
            [
                new("ListPredicateAdds", "list.Where(x => { if (x == 5) list.Add(11); return Ask.Odd(x); })"),
                new("ListSelectorAdds", "list.Select(x => { if (x == 5) list.Add(11); return Ask.Triple(x); })"),
                new("ListSelectorOfWhereAdds", "list.Where(x => Ask.Odd(x)).Select(x => { if (x == 5) list.Add(11); return Ask.Triple(x); })"),
                new("ArrayPredicateWrites", "array.Where(x => { array[^1] = x + 20; return Ask.Odd(x); })"),
                new("ArraySelectorWrites", "array.Select(x => { array[^1] = x + 20; return Ask.Triple(x); })"),
                new("ArrayPredicateAssigns", "array.Where(x => { array = [1]; return Ask.Odd(x); })"),
            ]
            select $$"""
                    public static void {{chain.Name}}{{end.Name}}()
                    {
                        List<int> list = [2, 5, 7, 9, 3];
                        int[] array = [2, 5, 7, 9, 3];
                        {{end.Put(chain.Text)}}
                        Log.Result(list.Count);
                        Log.Result(array);
                    }
                """;
        var later =
            from end in LinqParts.Ends
            from chain in LinqParts.Chains
            where chain.Name.Length > 0
            select $$"""
                    public static void ChangedAfterMade{{chain.Name}}{{end.Name}}()
                    {
                        List<int> list = [2, 5];
                        int[] array = [2, 5, 7];
                        var limit = 4;
                        var overList = {{chain.Put("list")}};
                        var overArray = {{chain.Put("array")}};
                        limit = 6;
                        list.Add(9);
                        array[0] = 21;
                        array = [];
                        {{end.Put("overList")}}
                        {{end.Put("overArray")}}
                        list.Add(15);
                        limit = 10;
                        {{end.Put("overList")}}
                    }
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Mutation;

            public static class Cases
            {
            {{string.Join("\n", bodies)}}
            {{string.Join("\n", lambdas)}}
            {{string.Join("\n", later)}}

                public static void ArrayBodyWritesAhead()
                {
                    int[] array = [1, 2, 3, 5];
                    foreach (var x in array.Where(x => Ask.Odd(x))) { Log.Body(x); array[^1] += 2; array[2] = 8; }
                }

                public static void BodyMovesTheLimitOfThePredicate()
                {
                    var limit = 0;
                    foreach (var x in new Tracked(1, 2, 3, 4, 5).Where(x => Ask.Above(x, limit))) { Log.Body(x); limit = x + 1; }
                }

                public static void ALambdaCountsItsCalls()
                {
                    var calls = 0;
                    var query = new Tracked(1, 2, 3).Where(x => ++calls > 1).Select(x => x * 10 + calls);
                    Log.Result(calls);
                    foreach (var x in query) { Log.Body(x); calls++; }
                    Log.Result(calls);
                    Log.Result(query.Count());
                    Log.Result(calls);
                }

                public static void AnIteratorSeesItsListChange()
                {
                    List<int> list = [1, 2];
                    foreach (var x in ByIndex(list)) { Log.Body(x); if (list.Count < 4) list.Add(x + 10); }
                }

                private static IEnumerable<int> ByIndex(List<int> list)
                {
                    for (var i = 0; i < list.Count; i++) yield return list[i];
                }

                public static void AnIteratorsOwnLoopFindsTheChange()
                {
                    List<int> list = [1, 2];
                    foreach (var x in ByLoop(list)) { Log.Body(x); list.Add(x + 10); }
                }

                private static IEnumerable<int> ByLoop(List<int> list)
                {
                    foreach (var x in list) yield return x;
                }
            }
            """;
    }
}

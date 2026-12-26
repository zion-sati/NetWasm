// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// A query or enumerator that something else can see: returned, stored, boxed, compared, handed to a method the compiler
// cannot look into, or driven by hand, with Current read before the first element and after the last.
public sealed class LinqEscapesContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AQueryThatLeavesItsMethodKeepsItsBehavior() => runner.Run(LinqContractFixture.Create("Escapes", Cases()));

    private static string Cases()
    {
        var byHand =
            from source in LinqParts.Sources
            from chain in LinqParts.Chains
            where chain.Name.Length > 0 || source.Name is "Plain" or "Guarded"
            select $$"""
                    public static void ByHand{{source.Name}}{{chain.Name}}()
                    {
                        int[] data = [2, 5, 7];
                        var limit = 4;
                        var query = {{chain.Put(source.Text)}};
                        var enumerator = query.GetEnumerator();
                        Log.Result(ReferenceEquals(query, enumerator));
                        Log.Result(enumerator.Current);
                        while (enumerator.MoveNext()) { Log.Body(enumerator.Current); Log.Body(enumerator.Current); }
                        Log.Result(enumerator.Current);
                        Log.Result(enumerator.MoveNext());
                        Log.Result(enumerator.Current);
                        enumerator.Dispose();
                        enumerator.Dispose();
                        Log.Result(enumerator.MoveNext());
                        Log.Result(enumerator.Current);
                    }

                    public static void LeftHalfway{{source.Name}}{{chain.Name}}()
                    {
                        int[] data = [2, 5, 7];
                        var limit = 4;
                        var enumerator = {{chain.Put(source.Text)}}.GetEnumerator();
                        Log.Result(enumerator.MoveNext());
                        enumerator.Dispose();
                        Log.Result(enumerator.Current);
                        Log.Result(enumerator.MoveNext());
                    }
                """;
        return $$"""
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Linq;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LinqContracts.Escapes;

            public static class Cases
            {
                private static IEnumerable<int> s_query;
                private static object s_object;

                private static IEnumerable<int> Make(int limit) =>
                    new Tracked(1, 2, 3, 4).Where(x => Ask.Above(x, limit)).Select(x => Ask.Triple(x));

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Consume(IEnumerable<int> query)
                {
                    foreach (var x in query) Log.Body(x);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static T Opaque<T>(T value) => value;

            {{string.Join("\n\n", byHand)}}

                public static void Returned()
                {
                    var query = Make(2);
                    Log.Made();
                    foreach (var x in query) Log.Body(x);
                }

                public static void PassedOn()
                {
                    var query = Make(2);
                    Consume(query);
                    foreach (var x in query) Log.Body(x);
                }

                public static void PassedOnInItsOwnLoop()
                {
                    var query = Make(2);
                    foreach (var x in query) { Log.Body(x); Consume(query); }
                }

                public static void Stored()
                {
                    s_query = Make(2);
                    foreach (var x in s_query) { Log.Body(x); s_query = Make(3); }
                    foreach (var x in s_query) Log.Body(x);
                }

                public static void StoredWhileItRuns()
                {
                    var query = Make(1);
                    foreach (var x in query)
                    {
                        if (x == 6) s_query = query;
                        Log.Body(x);
                    }
                    foreach (var x in s_query) Log.Body(x);
                }

                public static void InAnArray()
                {
                    IEnumerable<int>[] queries = [Make(3), Iterate.Plain([1]), new[] { 5, 6 }];
                    foreach (var query in queries) foreach (var x in query) Log.Body(x);
                    foreach (var x in queries[Opaque(0)]) Log.Body(x);
                }

                public static void AsAnObject()
                {
                    s_object = Make(3);
                    foreach (int x in (IEnumerable)s_object) Log.Body(x);
                    foreach (var x in (IEnumerable<int>)s_object) Log.Body(x);
                    Log.Result(s_object is IEnumerable<int>);
                    Log.Result(s_object is IEnumerable<long>);
                    Log.Result(s_object is IEnumerator<int>);
                    Log.Result(s_object is IDisposable);
                }

                public static void WhatAWhereIs()
                {
                    object query = new[] { 1, 2 }.Where(x => x > 1);
                    Log.Result(query is ICollection<int>);
                    Log.Result(query is IList<int>);
                    Log.Result(query is IEnumerator<int>);
                    Log.Result(query.GetType() == new[] { 3 }.Where(x => x > 2).GetType());
                }

                public static void Compared()
                {
                    var one = Make(2);
                    var other = Make(2);
                    Log.Result(ReferenceEquals(one, other));
                    Log.Result(one == other);
                    Log.Result(one.Equals(one));
                    var enumerator = one.GetEnumerator();
                    Log.Result(ReferenceEquals(one, enumerator));
                    Log.Result(ReferenceEquals(one, one.GetEnumerator()));
                    foreach (var x in one) Log.Body(x);
                }

                public static void TheInterfaceWithoutTypes()
                {
                    IEnumerator enumerator = ((IEnumerable)Make(2)).GetEnumerator();
                    while (enumerator.MoveNext()) Log.Body((int)enumerator.Current);
                    Log.Result(enumerator is IDisposable);
                    try { enumerator.Reset(); } catch (NotSupportedException exception) { Log.Raised(exception); }
                }

                public static void AnIteratorCannotBeReset()
                {
                    IEnumerator enumerator = Iterate.Plain([1]).GetEnumerator();
                    Log.Result(enumerator.MoveNext());
                    enumerator.Reset();
                }

                public static void AnEnumeratorReturned()
                {
                    var enumerator = Started();
                    Log.Body(enumerator.Current);
                    while (enumerator.MoveNext()) Log.Body(enumerator.Current);
                    enumerator.Dispose();
                }

                private static IEnumerator<int> Started()
                {
                    var enumerator = Make(1).GetEnumerator();
                    enumerator.MoveNext();
                    return enumerator;
                }

                public static void AnEnumeratorPassedOn()
                {
                    using var enumerator = Iterate.Guarded([1, 2, 3]).GetEnumerator();
                    enumerator.MoveNext();
                    Step(enumerator);
                    Log.Body(enumerator.Current);
                    Step(enumerator);
                    Log.Body(enumerator.Current);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Step(IEnumerator<int> enumerator) => Log.Result(enumerator.MoveNext());

                public static void OneOfTwoQueries()
                {
                    for (var i = 0; i < 2; i++)
                    {
                        var query = Opaque(i) == 0 ? Make(2) : Iterate.Plain([8, 9]);
                        foreach (var x in query) Log.Body(x);
                    }
                }

                public static void HeldByALambda()
                {
                    var query = Make(2);
                    Func<int> sum = () => query.Sum();
                    Log.Result(sum());
                    foreach (var x in query) Log.Body(x + sum());
                }
            }
            """;
    }
}

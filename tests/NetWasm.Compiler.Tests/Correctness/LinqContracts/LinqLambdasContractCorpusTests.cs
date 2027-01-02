// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// The delegates a query calls: method groups, instance methods, extension methods closed over their first argument, two
// targets in one delegate, one closure shared by two lambdas or kept after the loop, lambdas that query or assign.
public sealed class LinqLambdasContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void EveryFormOfDelegateIsCalledAsWritten() => runner.Run(LinqContractFixture.Create("Lambdas", Cases));

    private const string Cases = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.LinqContracts.Lambdas;

        public sealed class Bound(int limit)
        {
            public int Calls;
            public bool Above(int value) { Calls++; return Ask.Above(value, limit); }
        }

        public static class Extensions
        {
            public static bool AboveLength(this string text, int value) => Ask.Above(value, text.Length);
        }

        public static class Cases
        {
            private static Func<int, bool> s_kept;

            private static void Each(IEnumerable<int> query)
            {
                foreach (var x in query) Log.Body(x);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Opaque<T>(T value) => value;

            public static void MethodGroup()
            {
                foreach (var x in new Tracked(1, 2, 3).Where(Ask.Odd).Select(Ask.Triple)) Log.Body(x);
            }

            public static void InstanceMethod()
            {
                var bound = new Bound(1);
                foreach (var x in new Tracked(1, 2, 3).Where(bound.Above)) Log.Body(x);
                Log.Result(bound.Calls);
            }

            public static void InstanceMethodOfNull()
            {
                Bound bound = null;
                foreach (var x in new Tracked(1, 2, 3).Where(bound.Above)) Log.Body(x);
            }

            public static void ClosedExtensionMethod()
            {
                foreach (var x in new Tracked(1, 2, 3).Where("ab".AboveLength)) Log.Body(x);
            }

            public static void TwoTargetsLastAnswerCounts()
            {
                Func<int, bool> both = Ask.Odd;
                both += x => Ask.Above(x, 1);
                foreach (var x in new Tracked(1, 2, 3).Where(both)) Log.Body(x);
                both -= Ask.Odd;
                foreach (var x in new Tracked(1, 2, 3).Where(both)) Log.Body(x);
            }

            public static void ADelegateChosenAtRunTime()
            {
                for (var i = 0; i < 2; i++)
                {
                    Func<int, int> map = Opaque(i) == 0 ? Ask.Triple : x => Ask.Next(x);
                    foreach (var x in new Tracked(1, 2).Select(map)) Log.Body(x);
                }
            }

            public static void TwoLambdasOfOneClosure()
            {
                var seen = 0;
                foreach (var x in new Tracked(1, 2, 3).Where(x => { seen += x; return Ask.Odd(x); }).Select(x => x * 100 + seen)) Log.Body(x);
                Log.Result(seen);
            }

            public static void AClosureKeptAfterTheLoop()
            {
                var limit = 1;
                s_kept = x => { limit++; return x > limit; };
                foreach (var x in new Tracked(1, 2, 3, 4, 5).Where(x => Ask.Above(x, limit))) { Log.Body(x); Log.Result(s_kept(x)); }
                Log.Result(limit);
                Log.Result(s_kept(5));
                Log.Result(limit);
            }

            public static void AClosureForEachPass()
            {
                var kept = new List<Func<int>>();
                for (var i = 0; i < 3; i++)
                {
                    var limit = i;
                    kept.Add(() => limit);
                    foreach (var x in new Tracked(0, 1, 2).Where(x => Ask.Above(x, limit))) { Log.Body(x); limit += 10; }
                }
                foreach (var read in kept) Log.Result(read());
            }

            public static void ALambdaThatQueries()
            {
                int[] inner = [1, 2, 3];
                foreach (var x in new Tracked(1, 2, 3).Where(x => inner.Any(y => Ask.Above(y, x)))) Log.Body(x);
                foreach (var x in new Tracked(1, 2).Select(x => inner.Where(y => Ask.Above(y, x)).Sum())) Log.Body(x);
            }

            public static void ALambdaThatRunsItsOwnQuery()
            {
                IEnumerable<int> query = null;
                var depth = 0;
                query = new Tracked(1, 2).Select(x => { depth++; var sum = depth < 3 ? query.Sum() : 1; depth--; return x + sum; });
                Each(query);
            }

            public static void ALambdaThatAssignsItsParameter()
            {
                foreach (var x in new Tracked(1, 2, 3).Where(x => { x += 10; return Ask.Above(x, 11); })) Log.Body(x);
            }

            public static void ALambdaWithATryOfItsOwn()
            {
                foreach (var x in new Tracked(1, 0, 2).Select(x =>
                {
                    try { return 10 / x; }
                    catch (DivideByZeroException) { return -1; }
                    finally { Log.Add(On.Finally, x); }
                })) Log.Body(x);
            }

            public static void WithTheIndex()
            {
                foreach (var x in new Tracked(5, 6, 7, 8).Where((x, i) => Ask.Odd(i)).Select((x, i) => x * 10 + i)) Log.Body(x);
                var query = new Tracked(5, 6).Select((x, i) => x * 10 + i);
                Each(query);
                Each(query);
            }

            public static void ALambdaOfAGenericMethod()
            {
                Each(Pick(new Tracked(1, 2, 3), 2, static x => Ask.Triple(x)));
                Log.Result(Pick(["a", "b"], "b", static x => x + "c").First().Length);
            }

            private static IEnumerable<TResult> Pick<T, TResult>(IEnumerable<T> source, T wanted, Func<T, TResult> map) =>
                source.Where(x => EqualityComparer<T>.Default.Equals(x, wanted)).Select(map);

            public static void TheInstanceIsCaptured() => new Owner { Limit = 1 }.Run();

            private sealed class Owner
            {
                public int Limit;

                public void Run()
                {
                    foreach (var x in new Tracked(1, 2, 3, 4).Where(x => Ask.Above(x, Limit))) { Log.Body(x); Limit++; }
                    Log.Result(Limit);
                }
            }
        }
        """;
}

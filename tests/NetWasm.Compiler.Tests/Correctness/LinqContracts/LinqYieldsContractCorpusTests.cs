// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Iterator methods of each shape: no protected region, using, finally, finally in finally, several yields, one inside
// another, recursive, ended early, endless, and left before their end; alone and under a query.
public sealed class LinqYieldsContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AnIteratorMethodRunsItsBodyInPieces() => runner.Run(LinqContractFixture.Create("Yields", Cases()));

    private static readonly LinqPart[] Methods =
    [
        new("NoYield", "NoYield()"),
        new("Several", "Several(5)"),
        new("SeveralStoppingEarly", "Several(1)"),
        new("Branches", "Branches(6)"),
        new("NestedLoops", "NestedLoops(3)"),
        new("OneUsing", "OneUsing()"),
        new("TwoUsings", "TwoUsings()"),
        new("FinallyInFinally", "FinallyInFinally()"),
        new("FinallyInALoop", "FinallyInALoop(3)"),
        new("CatchBetween", "CatchBetween()"),
        new("ThrowsHalfway", "ThrowsHalfway()"),
        new("ThrowsInATry", "ThrowsInATry()"),
        new("ThrowsInAFinally", "ThrowsInAFinally()"),
        new("OverAQuery", "OverAQuery(new Tracked(1, 2, 3, 5))"),
        new("OverAnother", "OverAnother(new Tracked(1, 2, 3, 5))"),
        new("Recursive", "new Tree(4, new Tree(2, new Tree(1), new Tree(3)), new Tree(6, null, new Tree(7))).InOrder()"),
        new("Instance", "new Holder { Value = 3 }.Values()"),
        new("OfAStruct", "new Point { X = 3 }.Values()"),
        new("Generic", "Generic(7, 8)"),
        new("Endless", "Endless().TakeWhile(static x => x < 30)"),
        new("Iterated", "Iterate.Guarded([2, 7, 8])"),
        new("Local", "WithALocalFunction(4)"),
    ];

    private static readonly LinqPart[] Uses =
    [
        new("Whole", "foreach (var x in {0}) Log.Body(x);"),
        new("Broken", "foreach (var x in {0}) { Log.Body(x); if (x > 1) break; }"),
        new("Thrown", "foreach (var x in {0}) { Log.Body(x); if (x > 1) throw new Stop(20); }"),
        new("Abandoned", "var e = {0}.GetEnumerator(); for (var i = 0; i < 2 && e.MoveNext(); i++) Log.Body(e.Current);"),
        new("DisposedAtOnce", "var e = {0}.GetEnumerator(); e.Dispose(); Log.Result(e.MoveNext());"),
        new("Queried", "foreach (var x in {0}.Where(x => Ask.Odd(x)).Select(x => Ask.Triple(x))) Log.Body(x);"),
        new("Summed", "Log.Result({0}.Sum());"),
        new("Counted", "Log.Result({0}.Count());"),
        new("Copied", "Log.Result({0}.ToArray());"),
        new("Found", "Log.Result({0}.First(x => Ask.Above(x, 1)));"),
    ];

    private static string Cases()
    {
        var cases =
            from method in Methods
            from use in Uses
            select $$"""
                    public static void {{method.Name}}{{use.Name}}() { {{use.Put(method.Text)}} }
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Yields;

            public sealed class Held : IDisposable
            {
                private readonly int _number;
                public Held(int number) { _number = number; Log.Add(On.Made, number); }
                public void Dispose() => Log.Add(On.Dispose, _number);
            }

            public sealed class Tree(int value, Tree left = null, Tree right = null)
            {
                public IEnumerable<int> InOrder()
                {
                    if (left is not null) foreach (var x in left.InOrder()) yield return x;
                    Log.Step(value);
                    yield return value;
                    if (right is not null) foreach (var x in right.InOrder()) yield return x;
                }
            }

            public sealed class Holder
            {
                public int Value;
                public IEnumerable<int> Values() { yield return Value; Value++; yield return Value; }
            }

            public struct Point
            {
                public int X;
                public IEnumerable<int> Values() { yield return X; X++; yield return X; }
            }

            public static class Cases
            {
            {{string.Join("\n", cases)}}

                public static void AStructsIteratorHasItsOwnCopy()
                {
                    var point = new Point { X = 1 };
                    var query = point.Values();
                    point.X = 50;
                    foreach (var x in query) Log.Body(x);
                    foreach (var x in query) Log.Body(x);
                    Log.Result(point.X);
                }

                public static void AnObjectsIteratorSharesIt()
                {
                    var holder = new Holder { Value = 1 };
                    var query = holder.Values();
                    holder.Value = 50;
                    foreach (var x in query) Log.Body(x);
                    foreach (var x in query) Log.Body(x);
                    Log.Result(holder.Value);
                }

                public static void AnEnumeratorMethod()
                {
                    using var enumerator = OnlyAnEnumerator(3);
                    while (enumerator.MoveNext()) Log.Body(enumerator.Current);
                }

                private static IEnumerator<int> OnlyAnEnumerator(int count)
                {
                    Log.Step(1);
                    for (var i = 0; i < count; i++) yield return i;
                }

                public static void AnIteratorThatEntersItself()
                {
                    IEnumerator<int> enumerator = null;
                    enumerator = Enters(() => enumerator.MoveNext());
                    while (enumerator.MoveNext()) Log.Body(enumerator.Current);
                }

                private static IEnumerator<int> Enters(Func<bool> again)
                {
                    yield return 1;
                    Log.Result(again());
                    yield return 2;
                }

                private static IEnumerable<int> NoYield() { Log.Step(1); yield break; }

                private static IEnumerable<int> Several(int limit)
                {
                    Log.Step(1);
                    yield return 1;
                    Log.Step(2);
                    if (limit < 2) yield break;
                    yield return 2;
                    yield return limit;
                    Log.Step(3);
                }

                private static IEnumerable<int> Branches(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        switch (i % 3)
                        {
                            case 0: yield return i; break;
                            case 1: yield return i * 10; yield return i * 10 + 1; break;
                            default: Log.Step(i); break;
                        }
                    }
                }

                private static IEnumerable<int> NestedLoops(int count)
                {
                    for (var i = 0; i < count; i++)
                        for (var j = i; j < count; j++)
                            yield return i * 10 + j;
                }

                private static IEnumerable<int> OneUsing()
                {
                    using var held = new Held(1);
                    yield return 1;
                    yield return 2;
                    Log.Step(1);
                }

                private static IEnumerable<int> TwoUsings()
                {
                    using (new Held(1))
                    {
                        yield return 1;
                        using (new Held(2)) { yield return 2; yield return 3; }
                        yield return 4;
                    }
                    yield return 5;
                }

                private static IEnumerable<int> FinallyInFinally()
                {
                    try
                    {
                        yield return 1;
                        try { yield return 2; yield return 3; }
                        finally { Log.Add(On.Finally, 1); }
                        yield return 4;
                    }
                    finally { Log.Add(On.Finally, 2); }
                }

                private static IEnumerable<int> FinallyInALoop(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        try { if (i == 1) continue; yield return i; }
                        finally { Log.Add(On.Finally, i); }
                    }
                }

                private static IEnumerable<int> CatchBetween()
                {
                    yield return 1;
                    var value = 0;
                    try { value = Fail(1); }
                    catch (Stop stop) { value = stop.Reason; }
                    yield return value;
                    yield return 3;
                }

                private static IEnumerable<int> ThrowsHalfway() { yield return 1; yield return Fail(2); yield return 3; }

                private static IEnumerable<int> ThrowsInATry()
                {
                    try { yield return 1; yield return Fail(3); }
                    finally { Log.Add(On.Finally, 1); }
                }

                private static IEnumerable<int> ThrowsInAFinally()
                {
                    try { yield return 1; yield return 2; }
                    finally { Log.Add(On.Finally, 1); Fail(4); }
                }

                private static int Fail(int reason) => throw new Stop(reason);

                private static IEnumerable<int> OverAQuery(IEnumerable<int> source)
                {
                    foreach (var x in source.Where(x => Ask.Odd(x))) { Log.Step(x); yield return x; }
                }

                private static IEnumerable<int> OverAnother(IEnumerable<int> source)
                {
                    foreach (var x in OverAQuery(source)) yield return x + 1;
                    foreach (var x in OverAQuery(source)) yield return x + 2;
                }

                private static IEnumerable<T> Generic<T>(T first, T second) { yield return first; yield return second; }

                private static IEnumerable<int> Endless() { for (var i = 1; ; i *= 2) yield return i; }

                private static IEnumerable<int> WithALocalFunction(int count)
                {
                    foreach (var x in Local()) yield return x;
                    count++;
                    foreach (var x in Local()) yield return x;

                    IEnumerable<int> Local() { for (var i = count - 2; i < count; i++) yield return i; }
                }
            }
            """;
    }
}

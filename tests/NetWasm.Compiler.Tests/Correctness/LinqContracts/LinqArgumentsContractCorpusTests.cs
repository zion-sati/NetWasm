// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Null sources and delegates: the operator throws when it is called, before anything is read, and names the parameter;
// an iterator method throws only once it is enumerated; and the arguments are evaluated first either way.
public sealed class LinqArgumentsContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ANullArgumentThrowsWhenAndAsOnDesktop() => runner.Run(LinqContractFixture.Create("Arguments", Cases()));

    private static string Cases()
    {
        var calls =
            from arguments in (LinqPart[])
            [
                new("NullSource", "None().{0}(Predicate())"),
                new("NullDelegate", "Source().{0}((Func<int, bool>)null)"),
                new("BothNull", "None().{0}((Func<int, bool>)null)"),
            ]
            from method in (string[])["Where", "First", "Any", "Count"]
            select (Name: $"{arguments.Name}{method}", Text: arguments.Put(method));
        var selectors =
            from arguments in (LinqPart[])
            [
                new("NullSource", "None().{0}(Selector())"),
                new("NullDelegate", "Source().{0}((Func<int, int>)null)"),
                new("BothNull", "None().{0}((Func<int, int>)null)"),
            ]
            from method in (string[])["Select", "Sum"]
            select (Name: $"{arguments.Name}{method}", Text: arguments.Put(method));
        var alone =
            from method in (string[])["First", "Any", "Count", "Sum", "ToArray", "ToList"]
            select (Name: $"NullSource{method}Alone", Text: $"None().{method}()");
        var chained =
            from call in (LinqPart[])
            [
                new("SelectNullAfterWhere", "Source().Where(Predicate()).Select((Func<int, int>)null)"),
                new("WhereNullAfterSelect", "Source().Select(Selector()).Where((Func<int, bool>)null)"),
                new("WhereNullAfterWhere", "Source().Where(Predicate()).Where((Func<int, bool>)null)"),
                new("FirstNullAfterWhere", "Source().Where(Predicate()).First(null)"),
                new("ListWhereNull", "new List<int> { 1 }.Where((Func<int, bool>)null)"),
                new("ArraySelectNull", "new int[] { 1 }.Select((Func<int, int>)null)"),
                new("EmptyArraySelectNull", "new int[0].Select((Func<int, int>)null)"),
                new("NullListWhere", "((List<int>)null).Where(Predicate())"),
                new("NullArraySum", "((int[])null).Sum()"),
                new("NullSourceTake", "None().Take(1)"),
                new("NullSourceTakeNone", "None().Take(0)"),
                new("NullSourceSkip", "None().Skip(1)"),
                new("NullSourceTakeRange", "None().Take(1..2)"),
                new("NullSourceSelectMany", "None().SelectMany(x => new[] { x })"),
                new("SelectManyNull", "Source().SelectMany((Func<int, IEnumerable<int>>)null)"),
                new("SelectManyNullCollection", "Source().SelectMany((Func<int, IEnumerable<int>>)null, (x, y) => x + y)"),
                new("SelectManyNullResult", "Source().SelectMany(x => new[] { x }, (Func<int, int, int>)null)"),
                new("SelectManyNullAfterWhere", "Source().Where(Predicate()).SelectMany((Func<int, IEnumerable<int>>)null)"),
            ]
            select (call.Name, call.Text);
        var cases = calls.Concat(selectors).Concat(alone).Concat(chained).Select(static call => $$"""
                public static void {{call.Name}}() { var result = {{call.Text}}; Log.Made(); GC.KeepAlive(result); }
            """);
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Arguments;

            public static class Cases
            {
                private static IEnumerable<int> None() { Log.Step(1); return null; }
                private static IEnumerable<int> Source() { Log.Step(2); return new Tracked(1, 2, 3); }
                private static Func<int, bool> Predicate() { Log.Step(3); return Ask.Odd; }
                private static Func<int, int> Selector() { Log.Step(4); return Ask.Triple; }

            {{string.Join("\n", cases)}}

                public static void ForeachOverNull()
                {
                    foreach (var x in None()) Log.Body(x);
                }

                public static void AnIteratorsNullIsFoundOnTheFirstMoveNext()
                {
                    var query = Iterate.Plain(null);
                    Log.Made();
                    var enumerator = query.GetEnumerator();
                    Log.Made();
                    enumerator.MoveNext();
                }

                public static void AnIteratorsNullIsFoundUnderAQuery()
                {
                    var query = Iterate.Guarded(null).Where(x => Ask.Odd(x));
                    Log.Made();
                    foreach (var x in query) Log.Body(x);
                }

                public static void ACheckedIteratorThrowsAtTheCall()
                {
                    var query = Checked(null);
                    Log.Made();
                    foreach (var x in query) Log.Body(x);
                }

                private static IEnumerable<int> Checked(int[] values)
                {
                    ArgumentNullException.ThrowIfNull(values);
                    return Iterate.Plain(values);
                }

                public static void ANullEnumerator()
                {
                    foreach (var x in new Hollow().Where(x => Ask.Odd(x))) Log.Body(x);
                }

                private sealed class Hollow : IEnumerable<int>
                {
                    public IEnumerator<int> GetEnumerator() => null;
                    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
                }
            }
            """;
    }
}

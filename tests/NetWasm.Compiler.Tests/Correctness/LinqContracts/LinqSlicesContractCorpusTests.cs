// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Take and Skip at their edges: none, fewer than none, exactly all and more than there are; what they ask of the source
// once they have enough; a slice of a slice; ranges, from the end too; and what the ends that need no element read.
public sealed class LinqSlicesContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ASliceReadsWhatDesktopsReads() => runner.Run(LinqContractFixture.Create("Slices", Cases()));

    private static string Cases()
    {
        var counts =
            from source in LinqParts.Sources
            from slice in (LinqPart[])
            [
                new("Take", "{0}.Take(count)"),
                new("Skip", "{0}.Skip(count)"),
                new("SelectTake", "{0}.Select(x => Ask.Triple(x)).Take(count)"),
                new("SelectSkip", "{0}.Select(x => Ask.Triple(x)).Skip(count)"),
                new("WhereSkip", "{0}.Where(x => Ask.Odd(x)).Skip(count)"),
                new("TakeTake", "{0}.Take(count).Take(2)"),
                new("SkipSkip", "{0}.Skip(count).Skip(1)"),
                new("TakeSkip", "{0}.Take(count).Skip(1)"),
            ]
            from end in LinqParts.Ends
            where end.Name is "Foreach" or "First" or "Any" or "Count" or "ToArray" or "ToList"
            let name = $"{source.Name}{slice.Name}{end.Name}"
            select $$"""
                    public static void {{name}}() => OverCounts(static (data, count) => Q{{name}}(data, count));
                    private static void Q{{name}}(int[] data, int count) { {{end.Put(slice.Put(source.Text))}} }
                """;
        var ranges =
            from source in LinqParts.Sources
            from range in (LinqPart[])
            [
                new("Middle", "1..3"), new("ToTheEnd", "2.."), new("LastTwo", "^2.."), new("AllButTheLast", "..^1"),
                new("FromTheEndToTheStart", "^1..1"), new("Backward", "3..1"), new("PastTheEnd", "2..9"), new("BeforeTheStart", "^9..2"), new("Nothing", "0..0"),
            ]
            select $$"""
                    public static void {{source.Name}}Range{{range.Name}}()
                    {
                        int[] data = [2, 5, 4, 7];
                        foreach (var x in {{source.Text}}.Take({{range.Text}})) Log.Body(x);
                    }
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Slices;

            public static class Cases
            {
                private static void OverCounts(Action<int[], int> query)
                {
                    foreach (var count in (int[])[-1, 0, 1, 3, 4, int.MaxValue])
                    {
                        Log.Step(count);
                        try { query([2, 5, 7], count); }
                        catch (InvalidOperationException exception) { Log.Raised(exception); }
                    }
                }

            {{string.Join("\n", counts)}}
            {{string.Join("\n", ranges)}}

                public static void TheCountIsReadWhenTheQueryIsMade()
                {
                    var count = 1;
                    var taken = new Tracked(1, 2, 3).Take(count);
                    var skipped = new Tracked(1, 2, 3).Skip(count);
                    count = 3;
                    foreach (var x in taken) Log.Body(x);
                    foreach (var x in skipped) Log.Body(x);
                }

                public static void AListGrowsAfterItIsSliced()
                {
                    List<int> list = [1, 2];
                    var taken = list.Take(3);
                    var skipped = list.Skip(1);
                    list.Add(3);
                    list.Add(4);
                    Log.Result(taken.Count());
                    Log.Result(skipped.Count());
                    foreach (var x in taken) Log.Body(x);
                    foreach (var x in skipped) Log.Body(x);
                }

                public static void AListChangesInsideItsSlice()
                {
                    List<int> list = [1, 2, 3, 4];
                    foreach (var x in list.Skip(1).Take(2)) { Log.Body(x); list[^1] = 9; if (x == 2) list.Add(5); }
                }

                public static void AnArrayIsWrittenInsideItsSlice()
                {
                    int[] array = [1, 2, 3, 4];
                    foreach (var x in array.Skip(1).Take(3)) { Log.Body(x); array[^1] = 20; }
                }

                public static void PagesOfOneQuery()
                {
                    var query = new Tracked(1, 2, 3, 4, 5).Where(x => Ask.Odd(x));
                    for (var page = 0; page < 3; page++)
                    {
                        Log.Step(page);
                        foreach (var x in query.Skip(page * 2).Take(2)) Log.Body(x);
                    }
                }

                public static void AFaultPastTheSliceIsNotReached()
                {
                    foreach (var x in new Tracked(new Faults { MoveNext = 2 }, 1, 2, 3).Take(2)) Log.Body(x);
                }

                public static void AFaultInTheSkippedPart()
                {
                    foreach (var x in new Tracked(new Faults { MoveNext = 1 }, 1, 2, 3).Skip(2)) Log.Body(x);
                }

                public static void ASkippedElementIsNotRead()
                {
                    foreach (var x in new Tracked(new Faults { Current = 0 }, 1, 2, 3).Skip(1)) Log.Body(x);
                }
            }
            """;
    }
}

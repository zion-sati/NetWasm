// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Queries over references whose iterators are inlined into the method that enumerates them, against desktop .NET: what
// an iterator's fields held (its source, the delegate and what that captured, the current element) is then in the
// method's own locals. Every step allocates, so that a run with a collection before each allocation frees or moves any
// of them the method does not keep. The levels are named, as None and O0 fuse nothing.
public sealed class FusedReferenceQueryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FusedQueriesOverReferencesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("FusedReferenceQueries", "NetWasm.Correctness.FusedReferenceQueries", Source, [.. Enumerable.Range(0, 28)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.FusedReferenceQueries;

        public sealed class Item(string name)
        {
            public string Name { get; } = name;
            public Item Next { get; set; }
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                string text;
                try
                {
                    text = input switch
                    {
                        0 => Filtered(Names(9)),
                        1 => string.Join(",", Projected(Names(7))),
                        2 => Captured(Names(8), new Item("n1")),
                        3 => CapturedAndChanged(Names(6)),
                        4 => OnlyTheQueryHoldsItsSource(7),
                        5 => Nested(Names(4)),
                        6 => LeftEarly(Names(9)),
                        7 => LambdaThrows(Names(5)),
                        8 => SourceChanges(Names(5)),
                        9 => Pairs(6),
                        10 => Linked(Names(6)),
                        11 => ReadByAFinally(Names(5)),
                        12 => QueriedAgain(Names(4)),
                        13 => HandledInTheLoop(Names(5)),
                        14 => ReturnedThroughAFinally(Names(6)),
                        15 => BothThrow(Names(3)),
                        16 => Disposed(),
                        17 => MadeOnOnePath(Names(4), new Item("other")),
                        18 => CountedThenEnumerated(Names(5)),
                        19 => EnumeratedThenCounted(Names(5)),
                        20 => ProjectedTwice(Names(5)),
                        21 => ArrayTwiceUntilItThrows([.. Names(5)]),
                        22 => NestedInItself(),
                        23 => FilteredOrWhole(Names(3), true) + "|" + FilteredOrWhole(Names(3), false),
                        24 => ListChangedBetween(),
                        25 => ArrayChangedBetween([.. Names(4)]),
                        26 => ListChangedInTheSecondUse(Names(4)),
                        _ => Filtered(new List<string>()) + "|" + string.Join(",", Projected(new List<string>())),
                    };
                }
                catch (Exception exception)
                {
                    text = "threw " + exception.Message;
                }
                var sum = text.Length;
                foreach (var letter in text) sum = unchecked(sum * 31 + letter);
                return sum;
            }

            private static Item s_item;

            // Beside a query: the new object and the other one meet in a value the assignments copy.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeOnOnePath(List<string> source, Item other)
            {
                var text = "";
                for (var pass = 0; pass < 3; pass++)
                {
                    foreach (var name in source.Where(static name => name != "n1")) text += name + ",";
                    Item item;
                    s_item = item = pass % 2 == 0 ? new Item("new" + text) : other;
                    text += item.Name + s_item.Name + ";";
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<string> Names(int count)
            {
                var names = new List<string>();
                for (var index = 0; index < count; index++) names.Add("n" + index.ToString());
                return names;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Filtered(List<string> source)
            {
                var text = "";
                foreach (var name in source.Where(static name => (name + "x")[1] % 2 == 0)) text += name + ";";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string[] Projected(List<string> source) => source.Select(static name => name + name.Length.ToString()).ToArray();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Captured(List<string> source, Item start)
            {
                var text = "";
                foreach (var name in source.Where(name => string.CompareOrdinal(name + "!", start.Name) > 0)) text += name + start.Name;
                return text;
            }

            // The object the lambda reads is another after every element.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CapturedAndChanged(List<string> source)
            {
                var last = new Item("first");
                var text = "";
                foreach (var name in source.Where(name => (last.Name + name).Length > 3))
                {
                    text += last.Name + ">" + name + ";";
                    last = new Item(name + "'");
                }
                return text + last.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OnlyTheQueryHoldsItsSource(int count)
            {
                var text = "";
                foreach (var name in Names(count).Where(static name => name.Substring(1) != "3")) text += name + ".";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(List<string> source)
            {
                var text = "";
                foreach (var outer in source.Where(static name => (name + "x")[1] != '1'))
                {
                    foreach (var inner in source.Where(name => (name + outer) != "n2n0")) text += outer + inner + " ";
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LeftEarly(List<string> source)
            {
                foreach (var name in source.Where(static name => (name + "x")[1] > '2'))
                {
                    var longer = name + name;
                    if (longer == "n5n5") return longer + name;
                }
                return "none";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LambdaThrows(List<string> source)
            {
                var text = "";
                try
                {
                    foreach (var name in source.Where(static name => name != "n3" ? true : throw new InvalidOperationException(name + "?")))
                        text += name + "/";
                }
                catch (InvalidOperationException exception)
                {
                    text += exception.Message;
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SourceChanges(List<string> source)
            {
                var text = "";
                try
                {
                    foreach (var name in source.Where(static name => (name + "x").Length > 0))
                    {
                        text += name + "+";
                        if (name == "n2") source.Add(name + name);
                    }
                }
                catch (InvalidOperationException)
                {
                    text += "changed" + source.Count.ToString();
                }
                return text;
            }

            // An element that is a struct with references in it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Pairs(int count)
            {
                var pairs = new List<KeyValuePair<string, Item>>();
                foreach (var name in Names(count)) pairs.Add(new(name + "k", new Item(name + "v")));
                var text = "";
                foreach (var pair in pairs.Where(static pair => (pair.Value.Name + pair.Key) != "n1vn1k"))
                    text += pair.Key + pair.Value.Name + ",";
                return text;
            }

            // Objects the projection makes, which only what the loop builds holds.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Linked(List<string> source)
            {
                Item head = null;
                foreach (var item in source.Select(static name => new Item(name + "#")))
                {
                    item.Next = head;
                    head = item;
                }
                var text = "";
                for (; head is not null; head = head.Next) text += head.Name;
                return text;
            }

            private static string s_log = "";

            // What the loop wrote is read by a finally a throw enters, and by one a normal end runs.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadByAFinally(List<string> source)
            {
                s_log = "";
                for (var limit = 2; limit < 7; limit += 4)
                {
                    var last = "none";
                    var count = 0;
                    try
                    {
                        try
                        {
                            foreach (var name in source.Where(name => (name + "x").Length > count))
                            {
                                last = name + limit.ToString();
                                if (++count > limit) throw new InvalidOperationException(last + "!");
                            }
                        }
                        finally
                        {
                            s_log += last + count.ToString() + ";";
                        }
                    }
                    catch (InvalidOperationException exception)
                    {
                        s_log += exception.Message + last;
                    }
                }
                return s_log;
            }

            // Each pass starts from the first element again, after an end and after a break.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string QueriedAgain(List<string> source)
            {
                var text = "";
                for (var pass = 0; pass < 4; pass++)
                {
                    foreach (var name in source.Where(static name => (name + "x")[1] != '0'))
                    {
                        text += name + pass.ToString() + " ";
                        if (pass == 1 && name == "n2") break;
                    }
                }
                return text;
            }

            // One query twice: the second time starts from the first element, and sees what its source has become.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CountedThenEnumerated(List<string> source)
            {
                s_log = "";
                var query = source.Where(static name => Logged(name)[1] != '1');
                var text = query.Count().ToString() + ":";
                source.Add("n7");
                foreach (var name in query) text += name + ",";
                return text + s_log;
            }

            // The first time ends in a break, and the last finds a source that changes under it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string EnumeratedThenCounted(List<string> source)
            {
                s_log = "";
                var query = source.Where(static name => Logged(name)[1] != '1');
                var text = "";
                foreach (var name in query)
                {
                    text += name + ",";
                    if (name == "n2") break;
                }
                source.RemoveAt(0);
                text += query.Count().ToString() + ":";
                try
                {
                    foreach (var name in query)
                    {
                        text += name + ";";
                        if (name == "n3") source.Add("n8");
                    }
                }
                catch (InvalidOperationException)
                {
                    text += "changed";
                }
                return text + s_log;
            }

            // Both operators make one object, which each use of the query enumerates or copies.
            private static string ProjectedTwice(List<string> source)
            {
                s_log = "";
                var query = source.Where(static name => Logged(name)[1] != '1').Select(static name => Logged(name) + "!");
                var text = query.Count().ToString() + ":";
                source.Add("n7");
                foreach (var name in query)
                {
                    text += name;
                    if (name[1] == '3') break;
                }
                foreach (var name in query) text += "," + name;
                return text + "/" + s_log;
            }

            private static string ArrayTwiceUntilItThrows(string[] source)
            {
                s_log = "";
                var calls = 0;
                var query = source.Where(name => ++calls < 8 ? Logged(name)[1] != '1' : throw new InvalidOperationException(name));
                var text = "";
                try
                {
                    foreach (var name in query) text += name + ",";
                    foreach (var name in query) text += name + ";";
                }
                catch (InvalidOperationException exception)
                {
                    text += "threw " + exception.Message;
                }
                return text + "/" + calls + "/" + s_log;
            }

            // The list is never null here, so the operators are part of this method before their objects are looked at.
            private static string NestedInItself()
            {
                var source = new List<string> { "n1", "n2", "n3" };
                var query = source.Where(static name => name[1] != '2');
                var text = "";
                foreach (var outer in query)
                {
                    foreach (var inner in query) text += outer + inner + ",";
                }
                return text + query.Count();
            }

            // The query reads the list again each time: what was added, taken out or replaced since shows.
            private static string ListChangedBetween()
            {
                var source = new List<string> { "n1", "n2", "n3" };
                var query = source.Where(static name => name[1] != '2');
                var text = query.Count() + ":";
                source.Add("n4");
                source[0] = "n2";
                foreach (var name in query) text += name + ",";
                source.Clear();
                text += query.Count() + ":";
                source.Add("n5");
                foreach (var name in query) text += name + ";";
                return text;
            }

            private static string ArrayChangedBetween(string[] source)
            {
                var query = source.Where(static name => name[1] != '1').Select(static name => name + "!");
                var text = "";
                foreach (var name in query) text += name + ",";
                source[1] = "m7";
                source[0] = "m1";
                source = ["other"];
                foreach (var name in query) text += name + ";";
                return text + query.Count() + source[0];
            }

            // A list changed while it is enumerated ends the second use at the next element, not the first.
            private static string ListChangedInTheSecondUse(List<string> source)
            {
                var query = source.Where(static name => name[1] != '1').Select(static name => name + "!");
                var text = "";
                foreach (var name in query) text += name + ",";
                try
                {
                    foreach (var name in query)
                    {
                        text += name + ";";
                        source.Add("n9");
                    }
                }
                catch (InvalidOperationException)
                {
                    text += "changed";
                }
                return text + query.Count();
            }

            private static string FilteredOrWhole(List<string> source, bool filtered)
            {
                IEnumerable<string> query = filtered ? source.Where(static name => name[1] != '1') : source;
                var text = "";
                foreach (var name in query) text += name + ",";
                foreach (var name in query) text += name + ";";
                return text + query.Count();
            }

            private static string Logged(string name)
            {
                s_log += name[1];
                return name;
            }

            // The loop goes on after an element's own exception.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string HandledInTheLoop(List<string> source)
            {
                var text = "";
                foreach (var name in source.Where(static name => (name + "x")[1] != '3'))
                {
                    try
                    {
                        if (name == "n1") throw new InvalidOperationException(name + "e");
                        text += name + ",";
                    }
                    catch (InvalidOperationException exception)
                    {
                        text += exception.Message + "|";
                    }
                    finally
                    {
                        text += name.Length.ToString();
                    }
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReturnedThroughAFinally(List<string> source)
            {
                s_log = "";
                return Found(source) + s_log;

                static string Found(List<string> source)
                {
                    var seen = "";
                    try
                    {
                        foreach (var name in source.Where(static name => (name + "x")[1] > '1'))
                        {
                            seen += name;
                            if (name == "n4") return name + "=" + seen;
                        }
                    }
                    finally
                    {
                        s_log += "left" + seen;
                    }
                    return "none";
                }
            }

            // A predicate throws inside a loop over another query.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BothThrow(List<string> source)
            {
                var text = "";
                foreach (var outer in source.Where(static name => (name + "x").Length > 2))
                {
                    try
                    {
                        foreach (var inner in source.Where(name => name != outer ? true : throw new InvalidOperationException(outer + name)))
                            text += outer + inner + " ";
                    }
                    catch (InvalidOperationException exception)
                    {
                        text += "<" + exception.Message + ">";
                    }
                }
                return text;
            }

            // Disposing the query disposes its source, at the end, on a break and on a throw.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Disposed()
            {
                s_log = "";
                foreach (var name in Counted(3).Where(static name => name != "c1")) s_log += name + ",";
                foreach (var name in Counted(3).Where(static name => name != "c0"))
                {
                    s_log += name + "!";
                    break;
                }
                try
                {
                    foreach (var name in Counted(3).Where(static name => name != "c1" ? true : throw new InvalidOperationException(name + "?"))) s_log += name + ".";
                }
                catch (InvalidOperationException exception)
                {
                    s_log += exception.Message;
                }
                return s_log;
            }

            private static IEnumerable<string> Counted(int count)
            {
                try
                {
                    for (var index = 0; index < count; index++) yield return "c" + index.ToString();
                }
                finally
                {
                    s_log += "disposed;";
                }
            }
        }
        """;
}

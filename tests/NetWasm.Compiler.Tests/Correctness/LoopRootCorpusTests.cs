// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that hold references across calls that allocate, against desktop .NET. A reference the loop never assigns is
// written to its root slot before the loop alone, so each case here is a way the slot could come to hold something else
// on a pass: the variable assigned, its slot taken by another variable, a handler, a second way into the loop. Each pass
// allocates, so that a run with a collection before each allocation frees what no slot holds.
public sealed class LoopRootCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ReferencesHeldRoundLoopsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("LoopRoots", "NetWasm.Correctness.LoopRoots", Source, [.. Enumerable.Range(0, 13)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.LoopRoots;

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
                var text = input switch
                {
                    0 => Unchanged(Make("a"), Make("b"), 5),
                    1 => AssignedLate(Make("a"), 6),
                    2 => SharedSlots(5),
                    3 => Handled(Make("a"), 6),
                    4 => HandlerGoesOn(Make("a"), 6),
                    5 => EnteredTwice(Make("a"), 5, true) + EnteredTwice(Make("a"), 5, false),
                    6 => Nested(Make("a"), Make("b"), 4),
                    7 => NoPass(Make("a"), 0),
                    8 => Copied(Make("a"), Make("b"), 5),
                    9 => CopyOutlivesTheVariable(Make("a"), 5),
                    10 => ThroughAnAddress(Make("a"), 5),
                    11 => OnlyTheLoopHolds(5),
                    _ => Walk(6),
                };
                var hash = 17;
                foreach (var c in text) hash = unchecked(hash * 31 + c);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Item Make(string name) => new(name + name.Length.ToString());

            // Allocates enough to reuse what was freed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Name(int i)
            {
                var made = new Item("x" + i.ToString());
                return new Item(made.Name + "y").Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Join(Item a, Item b, string c) => Name(c.Length) + a.Name + b.Name + c;

            // Two arguments and a local, each unchanged for the whole loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Unchanged(Item first, Item second, int count)
            {
                var third = Make("c");
                var text = "";
                for (var i = 0; i < count; i++) text = Join(first, second, text.Length > 40 ? "" : text) + third.Name;
                return text + first.Name + second.Name + third.Name;
            }

            // The variable changes on one pass only, after the pass has used it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string AssignedLate(Item item, int count)
            {
                var text = "";
                for (var i = 0; i < count; i++)
                {
                    text += item.Name + Name(i);
                    if (i == 2) item = Make("late");
                }
                return text + item.Name;
            }

            // Variables of separate parts of a pass, which are never held at the same time and may share a slot, beside one
            // held throughout.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string SharedSlots(int count)
            {
                var kept = Make("kept");
                var text = "";
                for (var i = 0; i < count; i++)
                {
                    var first = Make("f" + i.ToString());
                    text += Name(i) + first.Name;
                    var second = Make("s" + i.ToString());
                    text += Name(i) + second.Name;
                    if ((i & 1) == 0)
                    {
                        var third = Make("t");
                        text += Name(i) + third.Name + kept.Name;
                    }
                }
                return text + kept.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throwing(int i, Item item)
            {
                var name = Name(i);
                if (i % 2 == 1) throw new InvalidOperationException(name + item.Name);
                return name;
            }

            // The whole pass is inside a try whose handler uses what the loop holds.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Handled(Item item, int count)
            {
                var other = Make("other");
                var text = "";
                for (var i = 0; i < count; i++)
                {
                    try { text += Throwing(i, item); }
                    catch (InvalidOperationException exception) { text += exception.Message + Name(i) + item.Name; }
                    finally { text += other.Name; }
                }
                return text;
            }

            // The handler goes straight on to the next pass, past the rest of the body.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string HandlerGoesOn(Item item, int count)
            {
                var text = "";
                for (var i = 0; i < count; i++)
                {
                    try { text += Throwing(i, item); }
                    catch (InvalidOperationException) { continue; }
                    text += Join(item, item, Name(i));
                }
                return text + item.Name;
            }

            // A jump into the middle of the loop's body.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string EnteredTwice(Item item, int count, bool middle)
            {
                var text = "";
                var i = 0;
                if (middle) goto Middle;
            Top:
                text += Name(i) + item.Name;
            Middle:
                text += item.Name + Name(i + 10);
                i++;
                if (i < count) goto Top;
                return text;
            }

            // The outer loop's reference is unchanged in both, the inner one's changes every outer pass.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(Item outer, Item inner, int count)
            {
                var text = "";
                for (var i = 0; i < count; i++)
                {
                    text += outer.Name + Name(i);
                    for (var j = 0; j < i; j++) text = Join(outer, inner, text.Length > 60 ? "" : text) + Name(j);
                    inner = Make("i" + i.ToString());
                }
                return text + inner.Name + outer.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string NoPass(Item item, int count)
            {
                var text = "";
                for (var i = 0; i < count; i++) text += item.Name + Name(i);
                var after = Make("after");
                return text + Name(9) + after.Name;
            }

            // The variable is on the evaluation stack while a later argument assigns it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Copied(Item item, Item other, int count)
            {
                var text = "";
                for (var i = 0; i < count; i++)
                {
                    text += Join(item, item = Make("new" + i.ToString()), Name(i));
                    text += Join(item, other, Name(i));
                }
                return text;
            }

            // The variable's last use is the copy of it that a call takes after others that allocate.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string CopyOutlivesTheVariable(Item seed, int count)
            {
                var text = "";
                for (var i = 0; i < count; i++)
                {
                    var made = Make(seed.Name + i.ToString());
                    text += Join(made, Make("second"), Name(i) + Name(i + 1));
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Replace(ref Item item, int i)
            {
                item = Make("r" + i.ToString());
                return Name(i);
            }

            // The loop assigns the variable through its address alone.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThroughAnAddress(Item item, int count)
            {
                var text = "";
                for (var i = 0; i < count; i++) text += Join(item, item, Replace(ref item, i)) + item.Name;
                return text + item.Name;
            }

            // Nothing else holds the array or its elements.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OnlyTheLoopHolds(int count)
            {
                var items = new Item[count];
                for (var i = 0; i < items.Length; i++) items[i] = Make("o" + i.ToString());
                var text = "";
                foreach (var item in items) text += Name(text.Length) + item.Name;
                return text;
            }

            // The head is held for the whole loop, the element changes every pass and ends null.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Walk(int count)
            {
                var head = Make("head");
                var last = head;
                for (var i = 0; i < count; i++) last = last.Next = Make("w" + i.ToString());
                var text = "";
                for (var item = head; item is not null; item = item.Next) text += Name(text.Length) + item.Name + head.Name;
                return text + head.Name;
            }
        }
        """;
}

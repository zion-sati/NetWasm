// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Delegates held in locals of a method whose query fuses, which is where a call of one becomes a call of its method,
// against desktop .NET. Each case is a way the local could hold something else than one delegate over one method, or a
// way the direct call could differ from Invoke: what it passes as the target, and what runs before a null delegate throws.
public sealed class HeldDelegateCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CallsOfHeldDelegatesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("HeldDelegates", "NetWasm.Correctness.HeldDelegates", Source, [.. Enumerable.Range(0, 16)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.HeldDelegates;

        public struct Counter
        {
            public int Count;
            public int Add(int value) => Count += value;
        }

        public sealed class Holder(string name)
        {
            public string Say(int value) => name + value;
        }

        public static class Extensions
        {
            public static string Tag(this string text, int value) => text + value;
        }

        public static class EntryPoint
        {
            private static string log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                log = "";
                var list = new List<int> { 1, 2, 3, 4, 5, 6 };
                string text;
                try
                {
                    text = input switch
                    {
                        0 => Static(list),
                        1 => Chosen(list, true) + Chosen(list, false),
                        2 => Multicast(list),
                        3 => MayBeNull(list, true),
                        4 => MayBeNull(list, false),
                        5 => BoxedTarget(list),
                        6 => ObjectTarget(list, new Holder("h")),
                        7 => ClosedStatic(list, "t"),
                        8 => Captured(list),
                        9 => Reassigned(list),
                        10 => Variant(list),
                        11 => Throwing(list),
                        13 => Kept(list, new int[] { 4, 0, 9, 1, 8, 2 }),
                        14 => Kept(list, new int[] { 4, 0, 9 }),
                        15 => KeptInALoop(list, new int[] { 4, 0, 9, 1, 8, 2 }),
                        _ => Allocating(list),
                    };
                }
                catch (NullReferenceException)
                {
                    text = "null";
                }
                text += "|" + log;
                var hash = 17;
                foreach (var c in text) hash = hash * 31 + c;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Note(int value)
            {
                log += "n" + value;
                return value;
            }

            private static int Twice(int value) => value * 2;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Static(List<int> list)
            {
                Func<int, int> held = static value => value * 3;
                var sum = 0;
                foreach (var item in list.Where(static item => item % 2 == 0)) sum += held(item);
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Chosen(List<int> list, bool first)
            {
                Func<int, int> held = first ? static value => value + 1 : static value => value - 1;
                var sum = 0;
                foreach (var item in list.Where(static item => item % 2 == 0)) sum = sum * 7 + held(item);
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Multicast(List<int> list)
            {
                Func<int, int> held = static value => Note(value);
                held += static value => Note(value * 10);
                var sum = 0;
                foreach (var item in list.Where(static item => item % 3 == 0)) sum = sum * 7 + held(item);
                return sum.ToString();
            }

            // The argument is read before the delegate is found to be null.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MayBeNull(List<int> list, bool there)
            {
                Func<int, int> held = null;
                if (there) held = Twice;
                var sum = 0;
                foreach (var item in list.Where(static item => item > 4)) sum += held(Note(item));
                return sum.ToString();
            }

            // The method writes to the box the delegate holds, not to the variable it was made from.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BoxedTarget(List<int> list)
            {
                var counter = new Counter { Count = 100 };
                Func<int, int> held = counter.Add;
                var last = 0;
                foreach (var item in list.Where(static item => item % 2 == 0)) last = held(item);
                return last + "," + counter.Count + "," + held(0);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ObjectTarget(List<int> list, Holder holder)
            {
                Func<int, string> held = holder.Say;
                holder = null;
                var text = "";
                foreach (var item in list.Where(static item => item % 2 == 1)) text += held(item);
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ClosedStatic(List<int> list, string tag)
            {
                Func<int, string> held = tag.Tag;
                tag = "other";
                var text = "";
                foreach (var item in list.Where(static item => item % 2 == 1)) text += held(item);
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Captured(List<int> list)
            {
                var least = 2;
                var seen = 0;
                var text = "";
                foreach (var item in list.Where(item => { seen++; return item > least; }))
                {
                    text += item;
                    least++;
                }
                return text + "," + seen;
            }

            // The object with what the condition captures keeps the delegate as well.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Kept(List<int> list, ReadOnlyMemory<int> other)
            {
                var text = "";
                try
                {
                    foreach (var item in list.Where((item, at) => other.Span[at] + 3 > item)) text += item;
                }
                catch (IndexOutOfRangeException)
                {
                    text += "end";
                }
                return text;
            }

            // The second round takes the kept one, and finds what the first left.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string KeptInALoop(List<int> list, ReadOnlyMemory<int> other)
            {
                var text = "";
                var seen = 0;
                for (var round = 0; round < 3; round++)
                {
                    foreach (var item in list.Where((item, at) => { seen += round; return other.Span[at] + seen % 4 > item; })) text += item;
                    other = other.Slice(0, 6 - round);
                    list.RemoveAt(0);
                }
                return text + "," + seen;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Reassigned(List<int> list)
            {
                Func<int, int> held = static value => value;
                var text = "";
                foreach (var item in list.Where(static item => item < 5))
                {
                    text += held(item);
                    held = static value => value * 100;
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Variant(List<int> list)
            {
                Func<object, string> general = static value => value + "!";
                Func<string, object> held = general;
                var text = "";
                foreach (var item in list.Where(static item => item < 4)) text += held(item.ToString());
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throwing(List<int> list)
            {
                Func<int, int> held = static value => value == 4 ? throw new InvalidOperationException() : Note(value);
                var sum = 0;
                try
                {
                    foreach (var item in list.Where(static item => item > 1)) sum += held(item);
                }
                catch (InvalidOperationException)
                {
                    sum += 1000;
                }
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Allocating(List<int> list)
            {
                var kept = new List<string>();
                Func<int, string> held = value => new string((char)('a' + value), kept.Count + 1);
                foreach (var item in list.Where(static item => new object[item].Length != 3)) kept.Add(held(item));
                return string.Concat(kept);
            }
        }
        """;
}

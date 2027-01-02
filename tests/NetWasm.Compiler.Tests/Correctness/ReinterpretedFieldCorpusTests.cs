// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A field read again after a store through a reference that sees its memory as another type (Unsafe.As,
// MemoryMarshal.Cast), or by its own name after a read through such a reference, against desktop .NET: straight-line code
// and loops, objects, structs, elements and statics. The last four store through a reference of the field's own type.
public sealed class ReinterpretedFieldCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FieldsStoredThroughAnotherTypeMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ReinterpretedFields", "NetWasm.Correctness.ReinterpretedFields", Source, [.. Enumerable.Range(0, 16)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.ReinterpretedFields;

        public struct Wrap { public int V; }
        public struct Text { public string V; }
        public struct Inner { public int V; public int W; }
        public struct One { public int V; }
        public struct Refs { public int[] Items; public int Count; }
        public struct Outer { public int A; public Inner I; public One O; }
        public class Holder { public Inner I; public Refs R; }
        public class Pair { public int X, Y; }
        public class Node { public string Name; }

        public static class EntryPoint
        {
            private const MethodImplOptions N = MethodImplOptions.NoInlining;
            private static int s_count;
            private static readonly int[] s_four = { 10, 20, 30, 40 };

            public static int Trace() => s_count;

            public static int Run(int input)
            {
                s_count = 2;
                try
                {
                    return input switch
                    {
                        0 => FromSpan(new[] { new Inner { V = 1, W = 2 } }),
                        1 => FromClass(new Pair { X = 1, Y = 2 }),
                        2 => BackToClass(new Pair { Y = 2 }),
                        3 => BackToStruct(new Inner { W = 2 }),
                        4 => BackToElement(new[] { new Inner { W = 2 } }),
                        5 => FromStatic(),
                        6 => Reference(new Node { Name = "ab" }),
                        7 => LoopThroughReference(9),
                        8 => LoopThroughClass(9),
                        9 => LoopStatic(9),
                        10 => IndexAfterStore(new Pair { Y = 1000 }),
                        11 => LoopIndex(5),
                        12 => OwnPart(new Holder { I = new Inner { V = 2 } }),
                        13 => OwnWhole(new Outer { O = new One { V = 2 } }),
                        14 => OwnOther(new Outer { A = 3 }),
                        15 => OwnReference(new Holder()),
                        _ => -1,
                    };
                }
                catch (IndexOutOfRangeException)
                {
                    return -2;
                }
            }

            private static ref Wrap As(ref int value) => ref Unsafe.As<int, Wrap>(ref value);

            // Two elements' worth of ints: the second is the first Inner's W.
            [MethodImpl(N)]
            private static int FromSpan(Inner[] items)
            {
                Span<Wrap> wraps = MemoryMarshal.Cast<Inner, Wrap>(items.AsSpan());
                ref Inner item = ref items[0];
                ref Wrap wrap = ref wraps[1];
                int before = item.W;
                wrap.V = 5;
                return before * 10 + item.W;
            }

            private static int FromClass(Pair pair) => FromClass(pair, ref As(ref pair.Y));

            [MethodImpl(N)]
            private static int FromClass(Pair pair, ref Wrap wrap)
            {
                int before = pair.Y;
                wrap.V = 5;
                return before * 10 + pair.Y;
            }

            private static int BackToClass(Pair pair) => BackToClass(pair, ref As(ref pair.Y));

            [MethodImpl(N)]
            private static int BackToClass(Pair pair, ref Wrap wrap)
            {
                int before = wrap.V;
                pair.Y = 5;
                return before * 10 + wrap.V;
            }

            private static int BackToStruct(Inner item) => BackToStruct(ref item, ref As(ref item.W));

            [MethodImpl(N)]
            private static int BackToStruct(ref Inner item, ref Wrap wrap)
            {
                int before = wrap.V;
                item.W = 5;
                return before * 10 + wrap.V;
            }

            private static int BackToElement(Inner[] items) => BackToElement(items, ref As(ref items[0].W));

            [MethodImpl(N)]
            private static int BackToElement(Inner[] items, ref Wrap wrap)
            {
                int before = wrap.V;
                items[0].W = 5;
                return before * 10 + wrap.V;
            }

            private static int FromStatic() => FromStatic(ref As(ref s_count));

            [MethodImpl(N)]
            private static int FromStatic(ref Wrap wrap)
            {
                int before = s_count;
                wrap.V = 5;
                return before * 10 + s_count;
            }

            private static int Reference(Node node) => Reference(node, ref Unsafe.As<string, Text>(ref node.Name));

            [MethodImpl(N)]
            private static int Reference(Node node, ref Text text)
            {
                int before = node.Name.Length;
                text.V = "abcde";
                return before * 10 + node.Name.Length;
            }

            private static int LoopThroughReference(int count)
            {
                var outer = new Outer { A = 1 };
                return LoopThroughReference(ref outer, ref As(ref outer.A), count);
            }

            [MethodImpl(N)]
            private static int LoopThroughReference(ref Outer outer, ref Wrap wrap, int count)
            {
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + outer.A;
                    wrap.V = index;
                }
                return sum;
            }

            private static int LoopThroughClass(int count)
            {
                var pair = new Pair { Y = 1 };
                return LoopThroughClass(pair, ref As(ref pair.Y), count);
            }

            [MethodImpl(N)]
            private static int LoopThroughClass(Pair pair, ref Wrap wrap, int count)
            {
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + pair.Y;
                    wrap.V = index;
                }
                return sum;
            }

            private static int LoopStatic(int count) => LoopStatic(ref As(ref s_count), count);

            [MethodImpl(N)]
            private static int LoopStatic(ref Wrap wrap, int count)
            {
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + s_count;
                    wrap.V = index;
                }
                return sum;
            }

            private static int IndexAfterStore(Pair pair) => IndexAfterStore(pair, ref As(ref pair.Y), s_four);

            [MethodImpl(N)]
            private static int IndexAfterStore(Pair pair, ref Wrap wrap, int[] items)
            {
                int before = pair.Y;
                wrap.V = 1;
                return before + items[pair.Y];
            }

            private static int LoopIndex(int count)
            {
                var outer = new Outer { A = 1 };
                return LoopIndex(ref outer, ref As(ref outer.A), s_four, count);
            }

            [MethodImpl(N)]
            private static int LoopIndex(ref Outer outer, ref Wrap wrap, int[] items, int count)
            {
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    if ((uint)outer.A >= (uint)items.Length) return sum * 10 + 9;
                    sum += items[outer.A];
                    wrap.V = index * 2;
                }
                return sum;
            }

            private static int OwnPart(Holder holder) => OwnPart(holder, ref holder.I);

            [MethodImpl(N)]
            private static int OwnPart(Holder holder, ref Inner part)
            {
                Inner before = holder.I;
                part.V = 5;
                return before.V * 10 + holder.I.V;
            }

            private static int OwnWhole(Outer outer) => OwnWhole(ref outer, ref outer.O);

            [MethodImpl(N)]
            private static int OwnWhole(ref Outer outer, ref One part)
            {
                One before = outer.O;
                part.V = 5;
                One after = outer.O;
                return before.V * 10 + after.V;
            }

            private static int OwnOther(Outer outer) => OwnOther(ref outer, ref outer);

            [MethodImpl(N)]
            private static int OwnOther(ref Outer one, ref Outer other)
            {
                int before = one.A;
                one.O.V = 7;
                other.A = 5;
                return before * 100 + one.A * 10 + other.O.V;
            }

            private static int OwnReference(Holder holder)
            {
                holder.R = new Refs { Items = new[] { 1, 2, 3 }, Count = 3 };
                return OwnReference(holder, ref holder.R, new[] { 7, 8 });
            }

            [MethodImpl(N)]
            private static int OwnReference(Holder holder, ref Refs refs, int[] items)
            {
                int before = holder.R.Items.Length;
                refs.Items = items;
                refs.Count = items.Length;
                int sum = 0;
                for (int index = 0; index < holder.R.Count; index++) sum += holder.R.Items[index];
                return before * 100 + sum;
            }
        }
        """;
}

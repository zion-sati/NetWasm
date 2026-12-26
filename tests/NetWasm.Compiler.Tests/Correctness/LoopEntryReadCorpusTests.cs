// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop that starts with a field's read, against desktop .NET: what is seen before the read (nothing where the loop runs
// zero times, an exception or a call earlier in the first pass, a store in the loop's head), where its null check throws,
// and what changes the field while the loop runs.
public sealed class LoopEntryReadCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ReadsAheadOfALoopMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("LoopEntryReads", "NetWasm.Correctness.LoopEntryReads", Source, [.. Enumerable.Range(0, 20)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.LoopEntryReads;

        public sealed class Node { public int X, Y; public Node Next; public int[,] Grid = new int[3, 4]; }
        public static class Started { public static int S; static Started() { S = 40; EntryPoint.Seen(5); } }

        public static class EntryPoint
        {
            private const MethodImplOptions N = MethodImplOptions.NoInlining;
            private static int s_trace;

            public static int Trace() => s_trace;

            [MethodImpl(N)]
            public static int Seen(int value)
            {
                s_trace = s_trace * 3 + value;
                return value;
            }

            public static int Run(int input)
            {
                s_trace = 1;
                var node = new Node { X = 2, Y = 5, Next = new Node { X = 7 } };
                try
                {
                    return input switch
                    {
                        0 => First(null, node, 4),
                        1 => First(node, node, 4),
                        2 => AfterCall(null, 4),
                        3 => AfterThrow(null, new int[2], 9),
                        4 => WhileLoop(null, 0),
                        5 => WhileLoop(node, 5),
                        6 => Guarded(null, node, 0),
                        7 => StoreInHead(node, 4),
                        8 => InTry(null, node, 4),
                        9 => TryInLoop(null, node, 4),
                        10 => TryInLoop(node, node.Next, 4),
                        11 => Static(3),
                        12 => Moves(node, node.Next),
                        13 => Calls(node, 4),
                        14 => ThrowsLater(node, new int[3]),
                        15 => Joined(node, node.Next, 4),
                        16 => Nested(node, node.Next, 4),
                        17 => GridUnion(node, node.Next, 11),
                        18 => InHandler(node, node.Next, 4),
                        19 => Joined(null, node.Next, 4),
                        _ => -1,
                    };
                }
                catch (NullReferenceException)
                {
                    return -2;
                }
                catch (IndexOutOfRangeException)
                {
                    return -3 - node.X * 10;
                }
            }

            [MethodImpl(N)]
            private static int First(Node a, Node b, int count)
            {
                b.X = Seen(3);
                int sum = 0;
                do { sum += a.X; a.X = sum; } while (--count > 0);
                return sum;
            }

            [MethodImpl(N)]
            private static int AfterCall(Node a, int count)
            {
                int sum = 0;
                do { Seen(count); sum += a.X; } while (--count > 0);
                return sum;
            }

            [MethodImpl(N)]
            private static int AfterThrow(Node a, int[] items, int at)
            {
                int sum = 0;
                do { sum += items[at]; sum += a.X; } while (--at > 0);
                return sum;
            }

            [MethodImpl(N)]
            private static int WhileLoop(Node a, int count)
            {
                int sum = Seen(1);
                while (count > 0) { sum += a.X; count--; }
                for (int index = sum; index > 1; index--) sum += a.Y & 1;
                return sum;
            }

            [MethodImpl(N)]
            private static int Guarded(Node a, Node b, int count)
            {
                b.X = 9;
                int sum = 0;
                if (count > 0)
                {
                    do { sum += a.X; } while (--count > 0);
                }
                return sum + b.X;
            }

            [MethodImpl(N)]
            private static int StoreInHead(Node a, int count)
            {
                int sum = 0;
                do { a.X = count; sum = sum * 3 + a.X; a.Y = sum; } while (--count > 0);
                return sum + a.X;
            }

            [MethodImpl(N)]
            private static int InTry(Node a, Node b, int count)
            {
                b.X = 4;
                int sum = 1;
                try
                {
                    do { sum += a.X; } while (--count > 0);
                }
                catch (NullReferenceException)
                {
                    sum = sum * 7 + b.X;
                }
                finally
                {
                    Seen(2);
                }
                return sum;
            }

            [MethodImpl(N)]
            private static int TryInLoop(Node a, Node b, int count)
            {
                b.X = 4;
                int sum = 1;
                do
                {
                    try { sum += a.X; }
                    catch (NullReferenceException) { sum = sum * 7 + b.X; }
                }
                while (--count > 0);
                return sum;
            }

            [MethodImpl(N)]
            private static int Static(int count)
            {
                int sum = Seen(1);
                do { sum += Started.S; Started.S = sum; } while (--count > 0);
                return sum;
            }

            [MethodImpl(N)]
            private static int Moves(Node a, Node b)
            {
                b.Y = 1;
                int sum = 0;
                do { sum = sum * 3 + a.X; a = a.Next; } while (a != null);
                return sum;
            }

            [MethodImpl(N)]
            private static void Change(Node a) => a.X += 3;

            [MethodImpl(N)]
            private static int Calls(Node a, int count)
            {
                int sum = 0;
                do { sum = sum * 3 + a.X; if ((count & 1) == 0) Change(a); } while (--count > 0);
                return sum;
            }

            [MethodImpl(N)]
            private static int ThrowsLater(Node a, int[] items)
            {
                a.Next.X = 1;
                int index = 0;
                do { a.X |= items[index] + index * 2; } while (++index < 5);
                return a.X;
            }

            [MethodImpl(N)]
            private static int Joined(Node a, Node b, int count)
            {
                int sum = 0;
                if (b.X > 6) b.X = Seen(1); else sum = 2;
                do { sum += a.X; b.Y += sum; } while (--count > 0);
                return sum + b.Y;
            }

            [MethodImpl(N)]
            private static int Nested(Node a, Node b, int count)
            {
                b.X = 1;
                int sum = 0;
                do
                {
                    int inner = 3;
                    do { sum += a.X; a.X ^= inner; } while (--inner > 0);
                    b.X = sum;
                }
                while (--count > 0);
                return sum * 10 + a.X;
            }

            [MethodImpl(N)]
            private static int GridUnion(Node a, Node b, int bits)
            {
                a.X = 0;
                for (int row = 0; row < 3; row++)
                {
                    for (int column = 0; column < 4; column++) a.Grid[row, column] = row * bits + column;
                }
                int at = 0;
                do { a.X |= a.Grid[at % 3, at % 4] ^ b.X; } while (++at < 12);
                return a.X;
            }

            [MethodImpl(N)]
            private static int InHandler(Node a, Node b, int count)
            {
                int sum = 0;
                try
                {
                    b.X = Seen(2) / (count - count);
                }
                catch (DivideByZeroException) when (a.X + b.X > 0)
                {
                    b.X = 6;
                    do { sum += a.X; b.Y = sum; } while (--count > 0);
                }
                return sum + b.X;
            }
        }
        """;
}

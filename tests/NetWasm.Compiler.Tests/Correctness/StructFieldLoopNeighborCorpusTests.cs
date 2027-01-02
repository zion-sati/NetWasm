// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over a struct local, against desktop .NET, where one write reaches several fields: past the end of an inline array,
// over two fields at once, two calls away and over the whole struct before a throw, where a throw runs only a finally in the
// loop, and where a span in the struct gives way to a shorter one.
public sealed class StructFieldLoopNeighborCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WritesOverSeveralFieldsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("StructFieldLoopNeighbors", "NetWasm.Correctness.StructFieldLoopNeighbors", Source, [.. Enumerable.Range(0, 8)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.StructFieldLoopNeighbors;

        [InlineArray(4)]
        public struct Four
        {
            private int element;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Tailed
        {
            public int Head;
            public Four Items;
            public int Tail;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Point
        {
            public int X;
            public int Y;
            public int Z;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Move(int by)
            {
                Y += by;
                if (by > 2) throw new InvalidOperationException();
            }
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input) => input switch
            {
                0 => PastAnInlineArray(12),
                1 => ASpanOverAnInlineArray(12),
                2 => ALongOverTwoFields(12),
                3 => AFinallyInTheLoop(12),
                4 => ALoopInALoop(12),
                5 => TheWholeStructThenAThrow(12),
                6 => PastAFieldTwoCallsAway(12),
                _ => ASpanThatGetsShorter(12),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastAnInlineArray(int count)
            {
                var tailed = new Tailed { Tail = 3 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + tailed.Tail;
                    if (index % 3 == 1) Unsafe.Add(ref tailed.Items[0], 4) = index;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ASpanOverAnInlineArray(int count)
            {
                var tailed = new Tailed { Tail = 3 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + tailed.Items[2] + tailed.Tail;
                    if (index % 3 == 1) MemoryMarshal.CreateSpan(ref tailed.Head, 6)[index % 6] += index;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ALongOverTwoFields(int count)
            {
                var point = new Point { X = 1, Y = 2 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + point.Y;
                    if (index % 3 == 1) Unsafe.WriteUnaligned(ref Unsafe.As<int, byte>(ref point.X), ((long)index << 32) + 1);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AFinallyInTheLoop(int count)
            {
                var point = new Point { Y = 1 };
                int sum = 0;
                try
                {
                    for (int index = 0; index < count; index++)
                    {
                        try
                        {
                            if (index % 5 == 3) point.Move(index);
                            point.Z++;
                        }
                        finally
                        {
                            sum = sum * 3 + point.Y + point.Z;
                        }
                    }
                }
                catch (InvalidOperationException)
                {
                    sum += 7;
                }
                return sum * 3 + point.Y;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ALoopInALoop(int count)
            {
                var point = new Point { Y = 1 };
                int sum = 0;
                for (int round = 0; round < 3; round++)
                {
                    for (int index = 0; index < count; index++)
                    {
                        if (index % 4 == 1)
                        {
                            try
                            {
                                point.Move(index);
                            }
                            catch (InvalidOperationException)
                            {
                                sum++;
                            }
                        }
                        sum = sum * 3 + point.Y;
                    }
                    point.Y -= 3;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Replace(ref Point point, int index)
            {
                point = new Point { X = index, Y = index * 2, Z = index * 3 };
                if (index % 3 == 1) throw new InvalidOperationException();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TheWholeStructThenAThrow(int count)
            {
                Point point = default, copy = default;
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        if (index % 2 == 0) Replace(ref point, index);
                        copy = point;
                    }
                    catch (InvalidOperationException)
                    {
                        sum++;
                    }
                    sum = sum * 3 + point.Y + copy.Z;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreNext(ref int field, int value) => Unsafe.Add(ref field, 1) = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void PassOn(ref int field, int value) => StoreNext(ref field, value + 1);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastAFieldTwoCallsAway(int count)
            {
                var point = new Point { X = 1, Y = 2 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + point.Y;
                    if (index % 3 == 1) PassOn(ref point.X, index);
                }
                return sum;
            }

            private ref struct Window
            {
                public int Moves;
                public Span<int> Items;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Shorten(ref Window window, int[] shorter)
            {
                window.Moves++;
                window.Items = shorter;
                if (window.Moves == 2) throw new InvalidOperationException();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ASpanThatGetsShorter(int count)
            {
                var window = new Window { Items = new int[] { 1, 2, 3, 4, 5, 6, 7, 8 } };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        if (index % 4 == 2) Shorten(ref window, new int[] { index, index + 1, index + 2, index + 3 });
                        sum = sum * 3 + window.Items[index % 8];
                    }
                    catch (InvalidOperationException)
                    {
                        sum += window.Items[^1];
                    }
                    catch (IndexOutOfRangeException)
                    {
                        sum += window.Items.Length;
                    }
                }
                return sum * 3 + window.Moves;
            }
        }
        """;
}

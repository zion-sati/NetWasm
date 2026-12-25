// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over a struct local, against desktop .NET, where a field changes without an instruction that names it: a call that
// throws after it stored to the field, with the handler in the loop, and a field reached from its neighbor's address.
public sealed class StructFieldLoopAliasCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FieldsThatChangeUnnamedMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("StructFieldLoopAliases", "NetWasm.Correctness.StructFieldLoopAliases", Source, [.. Enumerable.Range(0, 15)])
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

        namespace NetWasm.Correctness.StructFieldLoopAliases;

        [StructLayout(LayoutKind.Sequential)]
        public struct Point
        {
            public int X;
            public int Y;
            public int Z;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void MoveAndThrow(int by)
            {
                Y += by;
                if (by > 2) throw new InvalidOperationException();
                Y += 100;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public readonly int Look() => X + Y * 3 + Z * 7;
        }

        // Its methods are inlined, so its fields are reached through its address, as a list builder's are.
        [StructLayout(LayoutKind.Sequential)]
        public struct Counter
        {
            private int first;
            private int second;

            public int Second => second;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Add(int by)
            {
                if (by % 3 != 1) second += by;
                else AddSlow(by);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void AddSlow(int by)
            {
                second += by * 100;
                if (by > 2) throw new InvalidOperationException();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void AddDeeper(int by) => AddSlow(by);

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void AddFromFirst(int by) => Unsafe.Add(ref first, 1) += by;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void AddFromFirstInACall(int by) => Unsafe.Add(ref first, 1) += by;
        }

        // More fields than a loop keeps in locals.
        public ref struct Wide
        {
            public int A, B, C, D, E, F, G;
            public Span<int> Values;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void ShortenAndThrow()
            {
                Values = Values.Slice(0, 1);
                throw new InvalidOperationException();
            }
        }

        public struct Holder
        {
            public string Name;
            public int Count;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void RenameAndThrow(int by)
            {
                Name = "n" + by;
                Count++;
                throw new InvalidOperationException();
            }
        }

        public static class EntryPoint
        {
            private static int seen;

            public static int Trace() => seen;

            public static int Run(int input)
            {
                seen = 0;
                return input switch
                {
                    0 => CaughtInTheLoop(30),
                    1 => ReadInTheHandler(30),
                    2 => CaughtByAFilter(30),
                    3 => AReferenceReplaced(30),
                    4 => FinallyThenCaught(30),
                    5 => StoredFromTheNeighbor(30),
                    6 => ReadFromTheNeighbor(30),
                    7 => StoredThroughASpan(30),
                    8 => StoredThroughAPointer(30),
                    9 => ReadThroughAPointer(30),
                    10 => CaughtUnderInlinedMethods(30),
                    11 => StoredFromTheNeighborUnderInlinedMethods(30),
                    12 => ThrownTwoCallsDown(30),
                    13 => StoredFromTheNeighborInACall(30),
                    _ => AShorterSpan(40),
                };
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtInTheLoop(int count)
            {
                var point = new Point { Y = 1 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        if (index % 3 == 1) point.MoveAndThrow(index);
                    }
                    catch (InvalidOperationException)
                    {
                        sum++;
                    }
                    sum = sum * 3 + point.Y;
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadInTheHandler(int count)
            {
                var point = new Point { Y = 1 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        if (index % 4 == 1) point.MoveAndThrow(index);
                        sum += point.Y;
                    }
                    catch (InvalidOperationException)
                    {
                        sum = sum * 5 + point.Y;
                    }
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtByAFilter(int count)
            {
                var point = new Point { Y = 1 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        if (index % 3 == 1) point.MoveAndThrow(index);
                    }
                    catch (InvalidOperationException) when (point.Y > 0)
                    {
                        sum += 9;
                    }
                    sum = sum * 3 + point.Y;
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AReferenceReplaced(int count)
            {
                var holder = new Holder { Name = "first" };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        if (index % 5 == 2) holder.RenameAndThrow(index);
                    }
                    catch (InvalidOperationException)
                    {
                        GC.Collect();
                    }
                    sum = sum * 3 + holder.Name.Length * 11 + holder.Name[holder.Name.Length - 1] + holder.Count;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FinallyThenCaught(int count)
            {
                var point = new Point { Y = 1 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        try
                        {
                            if (index % 3 == 1) point.MoveAndThrow(index);
                        }
                        finally
                        {
                            sum += point.Y;
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        seen++;
                    }
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredFromTheNeighbor(int count)
            {
                var point = new Point { X = 1, Y = 2, Z = 3 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + point.Y;
                    if (index % 3 == 1) Unsafe.Add(ref point.X, 1) += index;
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadFromTheNeighbor(int count)
            {
                var point = new Point { X = 1, Y = 2, Z = 3 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    point.Y += index;
                    if (index % 3 == 1) sum = sum * 3 + Unsafe.Add(ref point.X, 1);
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredThroughASpan(int count)
            {
                var point = new Point { X = 1, Y = 2, Z = 3 };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + point.Z + point.Y;
                    if ((index & 1) == 0) MemoryMarshal.CreateSpan(ref point.X, 3)[index % 3] += index;
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static unsafe int StoredThroughAPointer(int count)
            {
                var point = new Point { X = 1, Y = 2, Z = 3 };
                int* fields = &point.X;
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + point.Z + point.Y;
                    if ((index & 1) == 0) fields[index % 3] += index;
                }
                return sum + point.Look();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtUnderInlinedMethods(int count)
            {
                var counter = new Counter();
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        counter.Add(index);
                    }
                    catch (InvalidOperationException)
                    {
                        sum++;
                    }
                    sum = sum * 3 + counter.Second;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredFromTheNeighborUnderInlinedMethods(int count)
            {
                var counter = new Counter();
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + counter.Second;
                    if (index % 3 == 1) counter.AddFromFirst(index);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ThrownTwoCallsDown(int count)
            {
                var counter = new Counter();
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        if ((index & 1) == 0) counter.AddDeeper(index);
                    }
                    catch (InvalidOperationException)
                    {
                        sum++;
                    }
                    sum = sum * 3 + counter.Second;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredFromTheNeighborInACall(int count)
            {
                var counter = new Counter();
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + counter.Second;
                    if (index % 3 == 1) counter.AddFromFirstInACall(index);
                }
                return sum;
            }

            // The span that a caught exception leaves is one element long, so the next read of another element throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AShorterSpan(int count)
            {
                int[] storage = new int[64];
                for (int index = 0; index < storage.Length; index++) storage[index] = index + 1;
                var wide = new Wide { A = 1, B = 2, C = 3, D = 4, E = 5, F = 6, G = 7, Values = storage };
                int sum = 0;
                try
                {
                    for (int index = 0; index < count; index++)
                    {
                        sum += wide.A + wide.B + wide.C + wide.D + wide.E + wide.F + wide.G;
                        sum = sum * 3 + wide.Values[index];
                        try
                        {
                            if (index == 20) wide.ShortenAndThrow();
                        }
                        catch (InvalidOperationException)
                        {
                            sum++;
                        }
                    }
                }
                catch (IndexOutOfRangeException)
                {
                    return sum ^ 0x5555;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static unsafe int ReadThroughAPointer(int count)
            {
                var point = new Point { X = 1, Y = 2, Z = 3 };
                int* fields = &point.X;
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    point.Z += index;
                    if ((index & 3) == 1) sum = sum * 3 + fields[2];
                }
                return sum + point.Look();
            }
        }
        """;
}

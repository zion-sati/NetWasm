// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Objects only their method sees, against desktop .NET, of classes laid out in the order their fields are declared, where a
// struct field's own method reads or writes the object's fields next to it.
public sealed class ObjectFieldNeighborCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void MethodsThatReachTheNextFieldMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ObjectFieldNeighbors", "NetWasm.Correctness.ObjectFieldNeighbors", Source, [.. Enumerable.Range(0, 16)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.ObjectFieldNeighbors;

        [StructLayout(LayoutKind.Sequential)]
        public struct Cell
        {
            public int Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Store(int value) => Value = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void StoreNext(int value) => Unsafe.Add(ref Value, 1) = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void StoreBefore(int value) => Unsafe.Add(ref Value, -1) = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int LoadNext() => Unsafe.Add(ref Value, 1);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Fill(int value) => MemoryMarshal.CreateSpan(ref Value, 3).Fill(value);
        }

        [StructLayout(LayoutKind.Sequential)]
        public sealed class Box
        {
            public int First;
            public Cell A;
            public int B;
            public Cell C;
            public int Last;
        }

        [StructLayout(LayoutKind.Sequential)]
        public class Base
        {
            public Cell A;
            public int B;
        }

        [StructLayout(LayoutKind.Sequential)]
        public sealed class Derived : Base
        {
            public Cell C;
            public int D;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Pair
        {
            public Cell A;
            public int B;
            public Cell C;
        }

        [StructLayout(LayoutKind.Sequential)]
        public sealed class PairBox
        {
            public Pair Pair;
            public int Last;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WideCell
        {
            public int V;
            public int W;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int NextTwo() => Unsafe.Add(ref this, 1).V;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void SetNextTwo(int value) => Unsafe.Add(ref this, 1).V = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public unsafe void SetNextTwoByPointer(int value)
            {
                fixed (int* first = &V) first[2] = value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int NextApart() => Unsafe.Add(ref this, 2).V;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void SetNextApart(int value) => Unsafe.Add(ref this, 2).V = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public unsafe void SetNextApartByPointer(int value)
            {
                fixed (int* first = &V) first[4] = value;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public sealed class TwoCells
        {
            public WideCell A;
            public WideCell B;
        }

        [StructLayout(LayoutKind.Sequential)]
        public sealed class ApartCells
        {
            public WideCell A;
            public WideCell Between;
            public WideCell B;
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input) => input switch
            {
                0 => AStoreInALoop(9),
                1 => AStoreToTheNextField(9),
                2 => AStoreToTheFieldBefore(9),
                3 => AReadOfTheNextField(9),
                4 => ASpanOverThreeFields(9),
                5 => AStoreInADerivedClass(9),
                6 => AStoreFromANestedField(9),
                7 => AStoreToItself(9),
                8 => AReadOfCellsNextToEachOther(9),
                9 => AStoreToCellsNextToEachOther(9),
                10 => AStoreThroughAPointerToCellsNextToEachOther(9),
                11 => AStoreToCellsNextToEachOtherInALoop(9),
                12 => AReadOfCellsApart(9),
                13 => AStoreToCellsApart(9),
                14 => AStoreThroughAPointerToCellsApart(9),
                _ => AStoreToCellsApartInALoop(9),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreInALoop(int count)
            {
                var box = new Box();
                box.B = 2;
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + box.B;
                    box.A.StoreNext(index);
                    sum += box.B;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreToTheNextField(int count)
            {
                var box = new Box();
                box.First = 1;
                box.B = 2;
                box.A.StoreNext(count);
                return box.B * 100 + box.First;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreToTheFieldBefore(int count)
            {
                var box = new Box();
                box.First = 1;
                box.B = 2;
                box.C.StoreBefore(count);
                box.A.StoreBefore(count + 1);
                return box.B * 100 + box.First;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AReadOfTheNextField(int count)
            {
                var box = new Box();
                box.B = count;
                box.Last = count + 5;
                return box.A.LoadNext() * 100 + box.C.LoadNext();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ASpanOverThreeFields(int count)
            {
                var box = new Box();
                box.B = 2;
                box.Last = 3;
                box.A.Fill(count);
                return box.B * 100 + box.C.Value * 10 + box.Last;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreInADerivedClass(int count)
            {
                var derived = new Derived();
                derived.B = 2;
                derived.D = 3;
                derived.A.StoreNext(count);
                derived.C.StoreNext(count + 1);
                return derived.B * 100 + derived.D;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreFromANestedField(int count)
            {
                var box = new PairBox();
                box.Last = 4;
                box.Pair.A.StoreNext(count);
                box.Pair.C.StoreNext(count + 1);
                return box.Pair.B * 100 + box.Last;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreToItself(int count)
            {
                var box = new Box();
                box.B = 2;
                box.A.Store(count);
                return box.A.Value * 100 + box.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AReadOfCellsNextToEachOther(int count)
            {
                var cells = new TwoCells();
                cells.A.V = count;
                cells.B.V = count * 2;
                cells.B.W = 7;
                return cells.A.NextTwo() * 100 + cells.B.V + cells.B.W;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreToCellsNextToEachOther(int count)
            {
                var cells = new TwoCells();
                cells.A.V = count;
                cells.B.V = count * 2;
                cells.B.W = 7;
                cells.A.SetNextTwo(count * 5);
                return cells.B.V * 100 + cells.B.W + cells.A.V + cells.A.W;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreThroughAPointerToCellsNextToEachOther(int count)
            {
                var cells = new TwoCells();
                cells.A.V = count;
                cells.B.V = count * 2;
                cells.B.W = 7;
                cells.A.SetNextTwoByPointer(count * 5);
                return cells.B.V * 100 + cells.B.W + cells.A.V + cells.A.W;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreToCellsNextToEachOtherInALoop(int count)
            {
                var cells = new TwoCells();
                cells.A.V = count;
                int log = 0;
                for (int index = 0; index < 6; index++)
                {
                    cells.A.SetNextTwo(index * count);
                    log = log * 3 + cells.B.V + cells.A.V;
                }
                return log * 31 + cells.B.V;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AReadOfCellsApart(int count)
            {
                var cells = new ApartCells();
                cells.A.V = count;
                cells.B.V = count * 2;
                cells.B.W = 7;
                return cells.A.NextApart() * 100 + cells.B.V + cells.B.W;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreToCellsApart(int count)
            {
                var cells = new ApartCells();
                cells.A.V = count;
                cells.B.V = count * 2;
                cells.B.W = 7;
                cells.A.SetNextApart(count * 5);
                return cells.B.V * 100 + cells.B.W + cells.A.V + cells.A.W;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreThroughAPointerToCellsApart(int count)
            {
                var cells = new ApartCells();
                cells.A.V = count;
                cells.B.V = count * 2;
                cells.B.W = 7;
                cells.A.SetNextApartByPointer(count * 5);
                return cells.B.V * 100 + cells.B.W + cells.A.V + cells.A.W;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStoreToCellsApartInALoop(int count)
            {
                var cells = new ApartCells();
                cells.A.V = count;
                int log = 0;
                for (int index = 0; index < 6; index++)
                {
                    cells.A.SetNextApart(index * count);
                    log = log * 3 + cells.B.V + cells.A.V;
                }
                return log * 31 + cells.B.V;
            }
        }
        """;
}

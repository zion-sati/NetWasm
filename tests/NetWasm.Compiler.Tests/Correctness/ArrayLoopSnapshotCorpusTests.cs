// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop reads an array's length and data from the snapshot its slot's last store (or method entry, for an argument)
// took. Each case changes what a slot holds between loops, against desktop .NET 11 at every level: another length,
// the same length with other data, null and then an array, an empty array, an argument stored before its loop, a store
// on one branch only, a rectangular array of another shape, a store inside the outer loop, and a shorter array read past
// its end (IndexOutOfRangeException) or a null one read (NullReferenceException). Others hold their arrays across calls
// that collect garbage before a loop reads them, so the loop takes its snapshot again.
public sealed class ArrayLoopSnapshotCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsReadTheArrayTheirSlotHolds(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ArrayLoopSnapshotCorpus",
            "NetWasm.Correctness.ArrayLoopSnapshots",
            Source,
            [.. Enumerable.Range(0, 20)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ArrayLoopSnapshots;

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                try
                {
                    return input switch
                    {
                        0 => OtherLength(3 + input),
                        1 => SameLengthOtherData(4),
                        2 => NullThenAssigned(5),
                        3 => EmptyThenFilled(input),
                        4 => StoredArgument(Fill(3, 2), 6),
                        5 => StoredOnOneBranch(input),
                        6 => StoredOnOneBranch(input + 1),
                        7 => RectangularOtherShape(2),
                        8 => StoredInsideOuterLoop(4),
                        9 => ShorterReadPastItsEnd(5),
                        10 => ShorterReadPastItsEnd(2),
                        11 => NullRead(input),
                        12 => StoredBeforeNestedLoops(3),
                        13 => HeldAcrossCalls(Fill(4, 3), 4),
                        14 => HeldAcrossCalls(null, 0),
                        15 => HeldAcrossCalls(null, 1),
                        16 => HeldAcrossCalls(Fill(2, 3), 4),
                        17 => RectangularHeldAcrossCalls(3, 3),
                        18 => RectangularHeldAcrossCalls(3, 4),
                        _ => HeldAcrossALoopThatCalls(5),
                    };
                }
                catch (IndexOutOfRangeException)
                {
                    return -1;
                }
                catch (NullReferenceException)
                {
                    return -2;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Fill(int length, int value)
            {
                var array = new int[length];
                for (var i = 0; i < array.Length; i++) array[i] = value + i;
                return array;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[]? MaybeNull(int input) => input > 100 ? new int[1] : null;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OtherLength(int length)
            {
                var array = Fill(length, 1);
                var sum = 0;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                array = Fill(length * 3, 10);
                for (var i = 0; i < array.Length; i++) sum += array[i] * (i + 1);
                return sum * 100 + array.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SameLengthOtherData(int length)
            {
                var array = Fill(length, 1);
                var sum = 0;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                array = Fill(length, 1000);
                for (var i = 0; i < array.Length; i++) sum += array[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NullThenAssigned(int length)
            {
                int[]? array = null;
                var sum = 0;
                for (var i = 0; i < length; i++) sum += i;
                array = Fill(length, 7);
                for (var i = 0; i < array.Length; i++) sum += array[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EmptyThenFilled(int input)
            {
                var array = new int[input - 3];
                var sum = 1;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                array = Fill(6, 3);
                for (var i = 0; i < array.Length; i++) sum += array[i];
                return sum * 10 + array.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredArgument(int[] array, int length)
            {
                var sum = 0;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                array = Fill(length, 50);
                for (var i = 0; i < array.Length; i++) sum += array[i];
                return sum * 100 + array.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredOnOneBranch(int input)
            {
                var array = Fill(2, 1);
                if ((input & 1) == 0) array = Fill(9, 4);
                var sum = 0;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                return sum * 100 + array.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RectangularOtherShape(int rows)
            {
                var matrix = new int[rows, 3];
                var sum = 0;
                for (var i = 0; i < matrix.GetLength(0); i++)
                    for (var j = 0; j < matrix.GetLength(1); j++) matrix[i, j] = i * 10 + j;
                for (var i = 0; i < matrix.GetLength(0); i++)
                    for (var j = 0; j < matrix.GetLength(1); j++) sum += matrix[i, j];
                matrix = new int[rows + 3, 1];
                for (var i = 0; i < matrix.GetLength(0); i++)
                    for (var j = 0; j < matrix.GetLength(1); j++) sum += matrix[i, j] + i;
                return sum * 100 + matrix.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredInsideOuterLoop(int rounds)
            {
                var sum = 0;
                for (var round = 1; round <= rounds; round++)
                {
                    var array = Fill(round, round);
                    for (var i = 0; i < array.Length; i++) sum += array[i];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ShorterReadPastItsEnd(int count)
            {
                var array = Fill(10, 1);
                var sum = 0;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                array = Fill(2, 100);
                for (var i = 0; i < count; i++) sum += array[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NullRead(int input)
            {
                var array = Fill(3, 1);
                var sum = 0;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                array = MaybeNull(input)!;
                for (var i = 0; i < array.Length; i++) sum += array[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Collect(int input)
            {
                var garbage = new int[64];
                GC.Collect();
                return garbage.Length + input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HeldAcrossCalls(int[]? argument, int count)
            {
                var array = Fill(4, 9);
                var sum = Collect(1);
                for (var i = 0; i < count; i++) sum += argument![i] * array[i];
                array = Fill(6, 20);
                sum += Collect(2);
                for (var i = 0; i < array.Length; i++) sum = sum * 3 + array[i];
                sum += Collect(3);
                for (var i = 0; i < count; i++) sum += argument![i] - array[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RectangularHeldAcrossCalls(int size, int read)
            {
                var left = new int[size, size];
                var right = new int[size, size + 1];
                Number(left);
                Number(right);
                var sum = Collect(4);
                for (var i = 0; i < size; i++)
                    for (var j = 0; j < read; j++) sum = sum * 7 + left[i, j] * right[i, j];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Number(int[,] matrix)
            {
                for (var i = 0; i < matrix.GetLength(0); i++)
                    for (var j = 0; j < matrix.GetLength(1); j++) matrix[i, j] = i * 5 + j + 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HeldAcrossALoopThatCalls(int size)
            {
                var array = Fill(size, 2);
                var sum = 0;
                for (var i = 0; i < 3; i++) sum += Collect(array[i]);
                for (var i = 0; i < array.Length; i++) sum = sum * 5 + array[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredBeforeNestedLoops(int size)
            {
                var array = Fill(size, 1);
                var sum = 0;
                for (var i = 0; i < array.Length; i++)
                    for (var j = 0; j < array.Length; j++) sum += array[i] * array[j];
                array = Fill(size + 2, 5);
                for (var i = 0; i < array.Length; i++)
                    for (var j = 0; j < array.Length; j++) sum += array[i] - array[j] + 1;
                return sum * 100 + array.Length;
            }
        }
        """;
}

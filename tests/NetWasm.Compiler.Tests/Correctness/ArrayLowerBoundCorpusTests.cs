// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over rectangular arrays against desktop .NET 11, in programs that differ only in how they create one more array:
// without lower bounds, or with them in each way a program can. A program with no such creation reads every lower bound as
// zero, so each way is a program of its own. The loops read and write inside the bounds and past each end of each
// dimension, over a null array, in a loop that catches, and the arrays reach them as arguments, fields and copies.
public sealed class ArrayLowerBoundCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData("Plain", "new int[4, 5]")]
    [InlineData("Instance", "(int[,])Array.CreateInstance(typeof(int), new[] { 4, 5 }, new[] { -2, 3 })")]
    [InlineData("InstanceFromArrayType", "(int[,])Array.CreateInstanceFromArrayType(typeof(int[,]), new[] { 4, 5 }, new[] { -2, 3 })")]
    [InlineData("Constructor", "Bounded(-2, 4, 3, 5)")]
    [InlineData("Vector", "Beside(Array.CreateInstance(typeof(int), new[] { 4 }, new[] { 3 }))")]
    [InlineData("Static", "Tables.Table")]
    [InlineData("StaticOwner", "Owners.First.Held")]
    public void RectangularLoopsMatchDesktop(string name, string created)
    {
        foreach (var optimization in new[] { FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz })
        {
            runner.Run(new(
                "ArrayLowerBound" + name,
                "NetWasm.Correctness.ArrayLowerBounds",
                Source.Replace("/*created*/", created, StringComparison.Ordinal),
                [.. Enumerable.Range(0, 16)])
            {
                ExposesLegacyTrace = false,
                Optimization = optimization,
                ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
                ReportAllMismatches = true,
            });
        }
    }

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ArrayLowerBounds;

        public static class EntryPoint
        {
            private static int[,]? s_field;

            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            private static extern int[,] Bounded(int first, int rows, int second, int columns);

            private static Array? s_vector;

            // An array only a static constructor makes, and one only the constructor of an object such a constructor makes.
            private static class Tables
            {
                public static readonly int[,] Table = (int[,])Array.CreateInstance(typeof(int), new[] { 4, 5 }, new[] { -2, 3 });
            }

            private sealed class Owner
            {
                public readonly int[,] Held = Bounded(-2, 4, 3, 5);
            }

            private static class Owners
            {
                public static readonly Owner First = new();
            }

            // A one-dimensional array with a lower bound (int[*]) beside a rectangular one without.
            private static int[,] Beside(Array vector)
            {
                s_vector = vector;
                return new int[4, 5];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[,] Create() => /*created*/;

            // Fills by the array's own bounds.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(int[,] array)
            {
                for (var row = array.GetLowerBound(0); row <= array.GetUpperBound(0); row++)
                    for (var column = array.GetLowerBound(1); column <= array.GetUpperBound(1); column++)
                        array[row, column] = row * 31 + column;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(int[,] array, int first, int rows, int second, int columns)
            {
                var sum = 0;
                for (var row = first; row < first + rows; row++)
                    for (var column = second; column < second + columns; column++)
                        sum = sum * 7 + array[row, column];
                return sum;
            }

            // Every index around both dimensions, its failures caught inside the loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Around(int[,]? array)
            {
                var sum = 0;
                for (var row = -4; row < 6; row++)
                {
                    for (var column = -2; column < 10; column++)
                    {
                        try
                        {
                            sum = sum * 5 + array![row, column];
                            array[row, column] ^= 1;
                        }
                        catch (IndexOutOfRangeException)
                        {
                            sum += 3;
                        }
                        catch (NullReferenceException)
                        {
                            sum += 11;
                        }
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Product(int[,] left, int[,] right)
            {
                var sum = 0;
                for (var row = 0; row < left.GetLength(0); row++)
                    for (var column = 0; column < right.GetLength(1); column++)
                        for (var at = 0; at < left.GetLength(1); at++)
                            sum += left[left.GetLowerBound(0) + row, left.GetLowerBound(1) + at] *
                                right[right.GetLowerBound(0) + at % right.GetLength(0), right.GetLowerBound(1) + column];
                return sum;
            }

            // What Array's own methods do with an array of any shape.
            private static int Shape(Array array)
            {
                var sum = array.Length * 1000 + array.Rank * 100;
                for (var dimension = 0; dimension < array.Rank; dimension++)
                    sum = sum * 31 + array.GetLowerBound(dimension) * 7 + array.GetUpperBound(dimension) * 3 + array.GetLength(dimension);
                foreach (int value in array) sum = sum * 3 + value;
                return sum;
            }

            private static int Throws(Action action)
            {
                try { action(); return 0; }
                catch (ArgumentOutOfRangeException) { return 1; }
                catch (ArgumentNullException) { return 2; }
                catch (ArgumentException) { return 3; }
                catch (RankException) { return 4; }
                catch (IndexOutOfRangeException) { return 5; }
                catch (ArrayTypeMismatchException) { return 6; }
                catch (InvalidCastException) { return 7; }
                catch (NullReferenceException) { return 8; }
                catch (NotSupportedException) { return 9; }
            }

            private static ref int At(int[,] array, int row, int column) => ref array[row, column];

            public static int Run(int input)
            {
                var array = Create();
                Fill(array);
                var other = new int[5, 4];
                Fill(other);
                switch (input)
                {
                    case 0: return Sum(array, array.GetLowerBound(0), 4, array.GetLowerBound(1), 5);
                    case 1: return Around(array) * 3 + Around(other);
                    case 2: return Around(null);
                    case 3: return Product(array, other) + Product(other, array);
                    case 4:
                        s_field = (int[,])array.Clone();
                        At(s_field, s_field.GetLowerBound(0) + 1, s_field.GetLowerBound(1) + 2) = 1000;
                        return Sum(s_field, s_field.GetLowerBound(0), 4, s_field.GetLowerBound(1), 5) - Sum(array, array.GetLowerBound(0), 4, array.GetLowerBound(1), 5);
                    case 5:
                        try { return Sum(array, array.GetLowerBound(0) - 1, 4, array.GetLowerBound(1), 5); }
                        catch (IndexOutOfRangeException) { return -5; }
                    case 6:
                        try { return Sum(array, array.GetLowerBound(0), 4, array.GetLowerBound(1) + 1, 5); }
                        catch (IndexOutOfRangeException) { return -6; }
                    case 7: return Shape(array) * 7 + Shape(other);
                    case 8:
                        Array.Copy(array, array.GetLowerBound(0) + 3, other, 2, 6);
                        return Shape(other) * 5 + Throws(() => Array.Copy(array, array.GetLowerBound(0) - 1, other, 0, 2)) +
                            Throws(() => Array.Copy(array, new int[20], 20)) * 10;
                    case 9:
                        Array.Clear(array, array.GetLowerBound(0) + 2, 5);
                        var sum = Shape(array);
                        Array.Clear(array);
                        return sum * 3 + Shape(array) + Throws(() => Array.Clear(array, array.GetLowerBound(0), 21));
                    case 10:
                        return Throws(() => Array.IndexOf((Array)array, 3)) + Throws(() => Array.Reverse((Array)array)) * 10 +
                            Throws(() => array.GetValue(1)) * 100 + Throws(() => array.GetLowerBound(2)) * 1000;
                    case 11:
                        if (s_vector is null) return -11;
                        for (var index = s_vector.GetLowerBound(0); index <= s_vector.GetUpperBound(0); index++) s_vector.SetValue(index * 5, index);
                        return Shape(s_vector) + Array.IndexOf(s_vector, 20) * 3 + Array.IndexOf(s_vector, 99) * 5 +
                            Throws(() => s_vector.GetValue(0)) * 7 + (s_vector is int[] ? 11 : 13);
                    case 12:
                        var vector = new[] { 1, 2, 3 };
                        Array.Resize(ref vector, 5);
                        vector[4] = 9;
                        return Shape(vector) + Array.IndexOf(vector, 9) + vector.GetLowerBound(0);
                    case 13:
                        object[,] covariant = new string[2, 3];
                        covariant[1, 2] = "a";
                        return Throws(() => covariant[0, 0] = 5) * 100 + ((string)covariant[1, 2]).Length + covariant.GetLowerBound(1) +
                            Throws(() => covariant[2, 0] = "b") * 1000 + Throws(() => covariant[0, -1] = "b") * 10000;
                    case 14:
                        array[array.GetLowerBound(0) + 1, array.GetLowerBound(1) + 1] = 77;
                        array.SetValue(78, array.GetLowerBound(0) + 2, array.GetLowerBound(1) + 2);
                        return (int)array.GetValue(array.GetLowerBound(0) + 1, array.GetLowerBound(1) + 1)! * 100 +
                            array[array.GetLowerBound(0) + 2, array.GetLowerBound(1) + 2];
                    default: return array.GetLowerBound(0) * 100 + array.GetUpperBound(1) + array.Rank * 1000;
                }
            }
        }
        """;
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop's reads of fields and statics move ahead of it only where reading once gives what every iteration reads, and
// where reading ahead shows nothing a loop that runs no iteration would not: each case's result is desktop's. Writes
// through a ref, a call, a store to the same field of another object and a static store keep the reads; a null receiver
// throws where the loop's test first reads it, inside its try, and nowhere when the loop runs no iteration; a type
// initializer that stores to a field the test read first is seen; a read guarded by a type test never runs on another
// type's object; a static read in a loop that runs no iteration runs no type initializer; reads the loop cannot
// change give their values in nested loops, through shifts and long bounds, and inside a try in the body; a loop whose
// test passes on entry throws for a null receiver of its body's first read where its first iteration would, inside its
// try, and after what the iteration does first; and an instance method's reads of its own fields give their values,
// also a struct's whose `this` points into an array element, a field or a static the loop overwrites whole. A jagged
// array's rows read ahead of the loop that uses them (Array2's d[i][j][k] = s[i][j][k]) give what each iteration reads:
// a null row throws at its use and a short row at the index out of its bounds, after what came before; rows are not
// read where the loop runs no iteration, before a side effect the iteration does first, or where the loop, directly or
// through a call, replaces one. Those loops run more than eight times, so the constant trip unroller, which runs before
// the hoister, leaves them loops.
public sealed class LoopInvariantReadCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsReadWhatEachIterationWouldRead(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopInvariantReadCorpus",
            "NetWasm.Correctness.LoopInvariantRead",
            Source,
            [.. Enumerable.Range(0, 58)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
            #nullable disable
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LoopInvariantRead;

            public interface IShape { }

            public sealed class Holder : IShape
            {
                public int F;
                public int Count;
                public long Wide;
                public int[][] Rows;
            }

            public struct Pair
            {
                public int A;
                public int B;

                // B changes each iteration; A does not.
                [MethodImpl(MethodImplOptions.NoInlining)]
                public int AddA(int n)
                {
                    for (var i = 0; i < n; i++) B += A;
                    return B;
                }
            }

            public sealed class Counter
            {
                public int F;
                public int Step;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int SumF(int n)
                {
                    var sum = 0;
                    for (var i = 0; i < n; i++) sum += F * Step;
                    return sum;
                }

                // F changes each iteration.
                [MethodImpl(MethodImplOptions.NoInlining)]
                public int BumpF(int n)
                {
                    var sum = 0;
                    for (var i = 0; i < n; i++)
                    {
                        F += Step;
                        sum += F;
                    }
                    return sum;
                }
            }

            public struct Cell
            {
                public int A;

                // `this` may point into what the loop overwrites: each iteration reads the new value.
                [MethodImpl(MethodImplOptions.NoInlining)]
                public int ReadWhileElementReplaced(Cell[] cells)
                {
                    var sum = 0;
                    for (var i = 0; i < 4; i++)
                    {
                        sum += A;
                        cells[0] = new Cell { A = A + 10 };
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int ReadWhileFieldReplaced(CellHolder holder)
                {
                    var sum = 0;
                    for (var i = 0; i < 4; i++)
                    {
                        sum += A;
                        holder.Cell = new Cell { A = A + 10 };
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int ReadWhileStaticReplaced()
                {
                    var sum = 0;
                    for (var i = 0; i < 4; i++)
                    {
                        sum += A;
                        CellStatic.Value = new Cell { A = A + 10 };
                    }
                    return sum;
                }
            }

            public sealed class CellHolder
            {
                public Cell Cell;
            }

            public static class CellStatic
            {
                public static Cell Value;
            }

            public sealed class Box<T>
            {
                public int Count;
                public T Value;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Sum()
                {
                    var sum = 0;
                    for (var i = 0; i < 3; i++) sum += Count + (Value is null ? 0 : 1);
                    return sum;
                }
            }

            public static class Shared
            {
                public static Holder Target = new Holder { F = 1 };
                public static int Initialized;
            }

            // An explicit static constructor whose only trace is another class's static.
            public static class Lazier
            {
                public static int Value;

                static Lazier()
                {
                    Shared.Initialized = 1;
                    Value = 9;
                }
            }

            // An explicit static constructor runs exactly at the first access, on desktop as here.
            public static class Late
            {
                public static int Value;

                static Late()
                {
                    Shared.Target.F = 100;
                    Value = 50;
                }
            }

            public static class EntryPoint
            {
                public static int Trace() => 0;

                private static int s_count;
                private static long s_wide;
                private static object s_shape;

                public static int Run(int input)
                {
                    var n = 3 + (input & 1);
                    s_count = n + 2;
                    s_wide = n + 1;
                    s_shape = new Holder();
                    try
                    {
                        return input switch
                        {
                            0 => StaticBound(),
                            1 => StaticBoundThroughRef(ref s_count),
                            2 => StaticBoundThroughCall(),
                            3 => FieldBoundStoredInLoop(new Holder { Count = n + 4 }),
                            4 => FieldStoredThroughOtherObject(Same(new Holder { Count = n + 4, F = 2 })),
                            5 => BodyReadNullNoIteration(null, 0),
                            6 => BodyReadNullIterations(null, n),
                            7 => TestReadNull(null),
                            8 => InitializerStoresTestedField(Shared.Target),
                            9 => TypeTestOverCall(new Holder(), n),
                            10 => GuardedReadOfOtherType("text", n),
                            11 => BodyReadProvenByTest(new Holder { Count = n, F = 7 }),
                            12 => Nested(new[] { new Holder { F = 2, Count = 3 }, new Holder { F = 5, Count = 2 } }),
                            13 => StructThroughRef(n),
                            14 => StaticStoredInLoop(n),
                            15 => TypeTestOfStatic(),
                            16 => ShiftedBound(new Holder { Count = 2 }),
                            17 => WideBound(new Holder { Wide = n + 3 }),
                            18 => ReadInTry(new Holder { Count = n, F = 4 }),
                            19 => TestReadNullInTry(null),
                            20 => BodyStaticNoIteration(input - 20),
                            21 => StoreThenThrowOut(new Holder { Count = n + 2, F = 3 }, n),
                            22 => CallThenBreak(new Holder { Count = n + 2, F = 3 }, n),
                            23 => CallThenContinue(new Holder { Count = n + 2, F = 3 }),
                            24 => StoreThenThrowCaughtInLoop(new Holder { Count = n + 2, F = 3 }),
                            25 => RethrowInLoop(new Holder { Count = n + 1, F = 3 }, n),
                            26 => FilterInLoop(new Holder { Count = n + 2, F = 3 }, n),
                            27 => NestedProvenByOuter(new Holder { Count = 2, F = 3 }, new Holder { Count = n }),
                            28 => NestedProvenByOuter(new Holder { Count = 0, F = 3 }, null),
                            29 => NestedOuterStores(new Holder { Count = 3, F = 1 }, new Holder { Count = n }),
                            30 => CallBeforeBreakTest(new Holder { Count = n + 2, F = 3 }, n),
                            31 => LaterLoopNewReceiver(new Holder { Count = n, F = 3 }, null, 0),
                            32 => EnteredBodyRead(null),
                            33 => EnteredBodyRead(new Holder { F = n }),
                            34 => EnteredBodyReadInTry(null),
                            35 => EnteredBodyReadAfterCount(null),
                            36 => ZeroTripBodyRead(null),
                            37 => EnteredReversedUnsigned(input == 37 ? null : new Holder { F = 2 }),
                            38 => EnteredReversedUnsigned(new Holder { F = n }),
                            39 => new Counter { F = n, Step = 2 }.SumF(n) * 1000 + new Counter { F = 1, Step = n }.BumpF(n),
                            40 => new Pair { A = n, B = 1 }.AddA(n + 1),
                            41 => new Box<string> { Count = n, Value = "x" }.Sum() * 100 + new Box<object> { Count = 2 }.Sum(),
                            42 => CellInArray(n),
                            43 => CellInField(n),
                            44 => CellInStatic(n),
                            45 => JaggedCopy(n),
                            46 => JaggedCopyBrokenRow(n, 0),
                            47 => JaggedCopyBrokenRow(n, 1),
                            48 => JaggedCopyBrokenRow(n, 2),
                            49 => ZeroTripRows(null, input - 49),
                            50 => ZeroTripConstantRows(null),
                            51 => RowReplacedInLoop(n),
                            52 => RowReplacedByCall(n),
                            53 => RowReplacedBetweenInnerLoops(n),
                            54 => ElementAfterSideEffect(new[] { Row(1, 10) }),
                            55 => RowOutOfRangeNoIteration(new Holder { Count = 2, Rows = new[] { new[] { 1 } } }, 5, 0),
                            56 => SumRows(new Holder { Count = 3, Rows = new[] { Row(1, 10), Row(n, 10) } }),
                            57 => SumRowsFirst(new Holder { Count = 3, Rows = new[] { Row(1, 10), Row(n, 10) } }),
                            _ => -1,
                        };
                    }
                    catch (NullReferenceException)
                    {
                        return -3;
                    }
                }

                private static Holder Same(Holder holder) => holder;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BodyStaticNoIteration(int count)
                {
                    var sum = 0;
                    for (var i = 0; i < count; i++) sum += Lazier.Value;
                    return sum * 10 + Shared.Initialized;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int StaticBound()
                {
                    var sum = 0;
                    for (var i = 0; i < s_count; i++) sum += i;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int StaticBoundThroughRef(ref int count)
                {
                    var iterations = 0;
                    for (var i = 0; i < s_count; i++) { count--; iterations++; }
                    return iterations * 10 + s_count;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Shrink() => s_count--;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int StaticBoundThroughCall()
                {
                    var iterations = 0;
                    for (var i = 0; i < s_count; i++) { Shrink(); iterations++; }
                    return iterations;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FieldBoundStoredInLoop(Holder h)
                {
                    var iterations = 0;
                    for (var i = 0; i < h.Count; i++) { h.Count--; iterations++; }
                    return iterations;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FieldStoredThroughOtherObject(Holder a)
                {
                    var b = Same(a);
                    var sum = 0;
                    for (var i = 0; i < a.Count; i++) { b.F++; sum += a.F; }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BodyReadNullNoIteration(Holder h, int count)
                {
                    var sum = 0;
                    for (var i = 0; i < count; i++) sum += h.F;
                    return sum + 11;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BodyReadNullIterations(Holder h, int count)
                {
                    var sum = 0;
                    for (var i = 0; i < count; i++) sum += h.F;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TestReadNull(Holder h)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++) sum += i;
                    return sum;
                }

                // The test reads h.F, then Late.Value, whose initializer stores 100 to h.F: the second test reads 100.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int InitializerStoresTestedField(Holder h)
                {
                    var count = 0;
                    while (h.F < Late.Value && count < 10) count++;
                    return count;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Touch() { }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TypeTestOverCall(object o, int count)
                {
                    var hits = 0;
                    for (var i = 0; i < count; i++) { if (o is IShape) hits++; Touch(); }
                    return hits;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int GuardedReadOfOtherType(object o, int count)
                {
                    var sum = 0;
                    for (var i = 0; i < count; i++) { if (o is Holder) sum += Unsafe.As<Holder>(o).F; sum++; }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BodyReadProvenByTest(Holder h)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++) sum += h.F;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Nested(Holder[] holders)
                {
                    var sum = 0;
                    for (var k = 0; k < holders.Length; k++)
                    {
                        var h = holders[k];
                        for (var i = 0; i < h.Count; i++) sum += h.F * (k + 1);
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int StructThroughRefLoop(ref Pair p, ref int a)
                {
                    var sum = 0;
                    for (var i = 0; i < p.B; i++) { a++; sum += p.A; }
                    return sum;
                }

                private static int StructThroughRef(int n)
                {
                    var p = new Pair { A = 1, B = n };
                    return StructThroughRefLoop(ref p, ref p.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int StaticStoredInLoop(int count)
                {
                    var sum = 0;
                    for (var i = 0; i < count; i++) { s_count++; sum += s_count; }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TypeTestOfStatic()
                {
                    var hits = 0;
                    for (var i = 0; i < s_count; i++) if (s_shape is IShape) hits++;
                    return hits;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ShiftedBound(Holder h)
                {
                    var iterations = 0;
                    for (var i = 0; i < (s_count << 1) + h.Count; i++) iterations++;
                    return iterations;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WideBound(Holder h)
                {
                    var iterations = 0;
                    for (long i = 0; i < h.Wide + s_wide; i++) iterations++;
                    return iterations;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ReadInTry(Holder h)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++)
                    {
                        try { sum += h.F; }
                        catch (InvalidOperationException) { sum = -100; }
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Bump(Holder h) => h.F += 5;

                // A store on a path that leaves the loop by a throw caught outside it.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int StoreThenThrowOut(Holder h, int n)
                {
                    var sum = 0;
                    try
                    {
                        for (var i = 0; i < h.Count; i++)
                        {
                            if (i == n)
                            {
                                h.F = 40;
                                throw new InvalidOperationException();
                            }
                            sum += h.F;
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        sum += h.F * 100;
                    }
                    return sum;
                }

                // A call on a path that leaves the loop by a break.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int CallThenBreak(Holder h, int n)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++)
                    {
                        if (i == n)
                        {
                            Bump(h);
                            break;
                        }
                        sum += h.F;
                    }
                    return sum * 10 + h.F;
                }

                // A call on a path that goes on to the next iteration.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int CallThenContinue(Holder h)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++)
                    {
                        if (i == 1)
                        {
                            Bump(h);
                            continue;
                        }
                        sum += h.F;
                    }
                    return sum;
                }

                // A store before a throw that a handler in the loop catches.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int StoreThenThrowCaughtInLoop(Holder h)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++)
                    {
                        try
                        {
                            if (i == 1)
                            {
                                h.F = 20;
                                throw new InvalidOperationException();
                            }
                        }
                        catch (InvalidOperationException)
                        {
                        }
                        sum += h.F;
                    }
                    return sum;
                }

                // A catch that rethrows, in the loop; the last iteration divides by zero.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RethrowInLoop(Holder h, int n)
                {
                    var sum = 0;
                    try
                    {
                        for (var i = 0; i < h.Count; i++)
                        {
                            try
                            {
                                sum += 10 / (n - i);
                            }
                            catch (DivideByZeroException)
                            {
                                throw;
                            }
                            sum += h.F;
                        }
                    }
                    catch (DivideByZeroException)
                    {
                        sum = -sum;
                    }
                    return sum;
                }

                // A filtered catch in the loop that goes on.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FilterInLoop(Holder h, int n)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++)
                    {
                        try
                        {
                            sum += 10 / (n - i);
                        }
                        catch (DivideByZeroException) when (h.F > 0)
                        {
                            sum += 1000;
                        }
                        sum += h.F;
                    }
                    return sum;
                }

                // The outer loop's test finds h not null for the inner loop; with no outer iteration, a null o is
                // never read.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int NestedProvenByOuter(Holder h, Holder o)
                {
                    var sum = 0;
                    for (var j = 0; j < h.Count; j++)
                    {
                        for (var i = 0; i < o.Count; i++) sum += h.F * (j + 1);
                    }
                    return sum;
                }

                // A call each iteration runs before a test that may break or go on.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int CallBeforeBreakTest(Holder h, int n)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++)
                    {
                        Bump(h);
                        if (i == n) break;
                        sum += h.F;
                    }
                    return sum;
                }

                // A loop after another that found h not null, once h holds another object; with no iteration, a
                // null h is never read.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int LaterLoopNewReceiver(Holder h, Holder other, int count)
                {
                    var sum = 0;
                    for (var i = 0; i < h.Count; i++) sum += h.F;
                    h = other;
                    for (var i = 0; i < count; i++) sum += h.F;
                    return sum;
                }

                private static int CellInArray(int n)
                {
                    var cells = new[] { new Cell { A = n } };
                    return cells[0].ReadWhileElementReplaced(cells);
                }

                private static int CellInField(int n)
                {
                    var holder = new CellHolder { Cell = new Cell { A = n } };
                    return holder.Cell.ReadWhileFieldReplaced(holder);
                }

                private static int CellInStatic(int n)
                {
                    CellStatic.Value = new Cell { A = n };
                    return CellStatic.Value.ReadWhileStaticReplaced();
                }

                // The test passes on entry, so the first iteration reads h.F first: a null h throws there.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int EnteredBodyRead(Holder h)
                {
                    var sum = 0;
                    for (var i = 1; i <= 400; i++) sum += h.F;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int EnteredBodyReadInTry(Holder h)
                {
                    var sum = 0;
                    try
                    {
                        for (var i = 0; i < 4; i++) sum += h.F;
                    }
                    catch (NullReferenceException)
                    {
                        return -7 - sum;
                    }
                    return sum;
                }

                // The first iteration counts before it reads h.F, so the count is seen.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int EnteredBodyReadAfterCount(Holder h)
                {
                    var count = 0;
                    var sum = 0;
                    try
                    {
                        for (var i = 0; i < 4; i++)
                        {
                            count++;
                            sum += h.F;
                        }
                    }
                    catch (NullReferenceException)
                    {
                        return -10 - count;
                    }
                    return sum;
                }

                // The test fails on entry: a null h is never read.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ZeroTripBodyRead(Holder h)
                {
                    var sum = 0;
                    for (var i = 5; i < 5; i++) sum += h.F;
                    return sum * 10 + 1;
                }

                // The bound comes first and the comparison is unsigned.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int EnteredReversedUnsigned(Holder h)
                {
                    var sum = 0;
                    for (uint i = 0; 10u > i; i++) sum += h.F;
                    return sum;
                }

                // The outer loop stores the field the inner loop reads, between inner loops.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int NestedOuterStores(Holder h, Holder o)
                {
                    var sum = 0;
                    for (var j = 0; j < h.Count; j++)
                    {
                        h.F += j * 10;
                        for (var i = 0; i < o.Count; i++) sum += h.F;
                    }
                    return sum;
                }

                private static int[] Row(int first, int length)
                {
                    var row = new int[length];
                    for (var k = 0; k < length; k++) row[k] = first + k;
                    return row;
                }

                private static int[][][] Cube(int seed)
                {
                    var cube = new int[3][][];
                    for (var i = 0; i < 3; i++)
                    {
                        cube[i] = new int[4][];
                        for (var j = 0; j < 4; j++)
                        {
                            cube[i][j] = new int[10];
                            for (var k = 0; k < 10; k++) cube[i][j][k] = seed + 100 * i + 10 * j + k;
                        }
                    }
                    return cube;
                }

                private static int Checksum(int[][][] cube)
                {
                    var sum = 0;
                    for (var i = 0; i < cube.Length; i++)
                        for (var j = 0; j < cube[i].Length; j++)
                            for (var k = 0; k < cube[i][j].Length; k++) sum = sum * 31 + cube[i][j][k];
                    return sum;
                }

                // Array2's copy: the k loop's test passes on entry, and nothing in it stores a row.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int JaggedCopy(int n)
                {
                    var s = Cube(n);
                    var d = Cube(0);
                    for (var loop = 2; loop != 0; loop--)
                        for (var i = 0; i < 3; i++)
                            for (var j = 0; j < 4; j++)
                                for (var k = 0; k < 10; k++)
                                    d[i][j][k] = s[i][j][k];
                    return Checksum(d);
                }

                // d[1][2] null, s[1][2] null, or s[2][3] two short: the copy throws at the element it reaches, after
                // copying what comes before it.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int JaggedCopyBrokenRow(int n, int broken)
                {
                    var s = Cube(n);
                    var d = Cube(0);
                    if (broken == 0) d[1][2] = null;
                    else if (broken == 1) s[1][2] = null;
                    else s[2][3] = new int[3];
                    var copied = 0;
                    try
                    {
                        for (var i = 0; i < 3; i++)
                            for (var j = 0; j < 4; j++)
                                for (var k = 0; k < 10; k++)
                                {
                                    d[i][j][k] = s[i][j][k];
                                    copied++;
                                }
                    }
                    catch (NullReferenceException)
                    {
                        return -1000 - copied;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        return -2000 - copied;
                    }
                    return copied;
                }

                // m is 0: no row is read, so the null cube is never used.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ZeroTripRows(int[][][] d, int m)
                {
                    var sum = 0;
                    for (var i = 0; i < 2; i++)
                        for (var k = 0; k < m; k++) sum += d[i][0][k];
                    return sum + 7;
                }

                // The k loop's test fails on entry.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ZeroTripConstantRows(int[][][] d)
                {
                    var sum = 0;
                    for (var i = 0; i < 2; i++)
                        for (var k = 12; k < 12; k++) sum += d[i][0][k];
                    return sum + 8;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Replace(int[][] rows, int[] row) => rows[1] = row;

                // The loop replaces the row it reads once the sum passes 25, which no test of k can split off: later reads
                // see the new row.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RowReplacedInLoop(int n)
                {
                    var rows = new[] { Row(1, 12), Row(10, 12) };
                    var other = Row(100 * n, 12);
                    var sum = 0;
                    for (var k = 0; k < 12; k++)
                    {
                        sum += rows[1][k];
                        if (sum > 25) rows[1] = other;
                    }
                    return sum;
                }

                // As RowReplacedInLoop, through a call.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RowReplacedByCall(int n)
                {
                    var rows = new[] { Row(1, 12), Row(10, 12) };
                    var other = Row(100 * n, 12);
                    var sum = 0;
                    for (var k = 0; k < 12; k++)
                    {
                        sum += rows[1][k];
                        if (sum > 25) Replace(rows, other);
                    }
                    return sum;
                }

                // The inner loops read rows[1], which the outer loop replaces between them.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RowReplacedBetweenInnerLoops(int n)
                {
                    var rows = new[] { Row(1, 10), Row(10, 10), Row(100 * n, 10) };
                    var sum = 0;
                    for (var j = 0; j < 10; j++)
                    {
                        for (var k = 0; k < 10; k++) sum += rows[1][k] * (j + 1);
                        rows[1] = rows[j % 2 == 0 ? 2 : 0];
                    }
                    return sum;
                }

                // Each iteration counts in a static before it reads rows[5], out of range: the first count is seen.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ElementAfterSideEffect(int[][] rows)
                {
                    try
                    {
                        for (var k = 0; k < 10; k++)
                        {
                            s_count++;
                            s_count += rows[5][k];
                        }
                    }
                    catch (IndexOutOfRangeException)
                    {
                        return -3000 - s_count;
                    }
                    return s_count;
                }

                // The outer test reads h.Count, so h is not null in the inner loop, whose h.Rows[idx] is out of range;
                // the inner loop runs no iteration, so nothing throws.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RowOutOfRangeNoIteration(Holder h, int idx, int m)
                {
                    var sum = 0;
                    for (var j = 0; j < h.Count; j++)
                        for (var k = 0; k < m; k++) sum += h.Rows[idx][k];
                    return sum + 9;
                }

                // h.Rows[i] in the inner loop, whose test passes on entry, inside a loop whose test reads h.Count.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SumRows(Holder h)
                {
                    var sum = 0;
                    for (var j = 0; j < h.Count; j++)
                        for (var i = 0; i < 2; i++)
                            for (var k = 0; k < 10; k++) sum = sum * 7 + h.Rows[i][k] + j;
                    return sum;
                }

                // As SumRows, but h.Rows[i] is the inner body's first read, so it runs first on every entry.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SumRowsFirst(Holder h)
                {
                    var sum = 0;
                    for (var j = 0; j < h.Count; j++)
                        for (var i = 0; i < 2; i++)
                            for (var k = 0; k < 10; k++) sum += h.Rows[i][k] * (j + 1);
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TestReadNullInTry(Holder h)
                {
                    try
                    {
                        var sum = 0;
                        for (var i = 0; i < h.Count; i++) sum += i;
                        return sum;
                    }
                    catch (NullReferenceException)
                    {
                        return -9;
                    }
                }
            }
            """;
}

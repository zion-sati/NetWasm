// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// `(uint)n < (uint)a.Length` makes the check of a[n] needless where it holds: for that array, that index and that side of the
// test. Here each method tests once and reads or writes once, with an index below zero, inside, at the end and beyond it; where
// anything between the two could differ, the access still throws. What each returns, throws and leaves in its arrays matches
// desktop.
public sealed class UnsignedIndexGuardCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.UnsignedIndexGuards;

        public struct Pair { public int A; public long B; }

        public sealed class Holder { public int[] Items = new int[0]; public int Size; public int Version; }

        public static class EntryPoint
        {
            private static readonly int[] s_indexes = [-1, int.MinValue, 0, 2, 3, 6, 7, 8, 9, 255, 256, 65537, int.MaxValue];

            public static int Run(int input)
            {
                var hash = 17L;
                foreach (var n in s_indexes)
                {
                    var (a, b) = (Data(7), Data(3));
                    hash = unchecked(hash * 31 + Guard(() => input switch
                    {
                        0 => Load(a, n),
                        1 => Store(a, n),
                        2 => LengthFirst(a, n),
                        3 => LeavesWhenBeyond(a, n),
                        4 => LeavesWhenLengthFirst(a, n),
                        5 => IndexMoved(a, n),
                        6 => IndexMovedBeforeTheAccess(a, n),
                        7 => ArrayReplaced(a, b, n),
                        8 => ArrayReplacedBeforeTheAccess(a, b, n),
                        9 => OtherArray(a, b, n),
                        10 => OtherArrayOfTheSameLength(a, b, n),
                        11 => OtherSide(a, n),
                        12 => UpToTheLength(a, n),
                        13 => LengthNotBeyond(a, n),
                        14 => Signed(a, n),
                        15 => Joined(a, n, n > 2),
                        16 => ListCount(new List<int>(a), b, n),
                        17 => ArrayInAField(a, b, n),
                        18 => FieldReplacedUnderAHeldArray(a, b, n),
                        19 => FieldReplaced(a, b, n),
                        20 => ByReference(a, b, n),
                        21 => IndexByReference(a, n),
                        22 => WhileInside(a, n, 2),
                        23 => AfterTheLoop(a, n, 3),
                        24 => ReadAgainAfterAStep(a, n),
                        25 => NarrowedAfter(a, n),
                        26 => NarrowedBefore(a, n),
                        27 => WideIndex(a, n * 4294967297L),
                        28 => WideIndex(a, n + 4294967296L),
                        29 => NextIndexTested(a, n),
                        30 => InATry(a, b, n),
                        31 => InAHandler(a, n),
                        32 => Pairs(Paired(7), n),
                        33 => Strings(["a", "b", "c", "d", "e", "f", "g"], n, "x"),
                        34 => Strings(["a", "b", "c", "d", "e", "f", "g"], n, new object()),
                        35 => Bytes([250, 251, 252, 253, 254, 255, 0], n),
                        36 => Load(null!, n),
                        37 => LengthStoredBefore(a, b, n),
                        38 => Added(n),
                        39 => Pushed(n),
                        40 => Small(a, (sbyte)n),
                        41 => Native(a, (nuint)(uint)n),
                        42 => TestedTwice(a, b, n),
                        43 => IndexSwapped(a, n, 2),
                        44 => IndexMovedInACatch(a, n, 1),
                        45 => ArrayReplacedInACatch(a, b, n, 1),
                        46 => EnteredBehindTheTest(a, n),
                        47 => IndexMovedByALambda(a, n),
                        48 => ArrayFromEitherSide(a, b, n, n == 6),
                        49 => SteppedBackIntoTheTestedSide(a, n),
                        50 => CutForTheTestOnEitherWidth(a, n + 4294967296L),
                        _ => throw new ArgumentOutOfRangeException(nameof(input)),
                    }));
                    foreach (var x in a) hash = unchecked(hash * 31 + x);
                    foreach (var x in b) hash = unchecked(hash * 31 + x);
                }
                return (int)(hash ^ (hash >> 32));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Load(int[] a, int n)
            {
                if ((uint)n < (uint)a.Length) return a[n] + 1;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Store(int[] a, int n)
            {
                if ((uint)n < (uint)a.Length) a[n] = n + 100;
                return n;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LengthFirst(int[] a, int n)
            {
                if ((uint)a.Length > (uint)n) return a[n] + 2;
                return -2;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LeavesWhenBeyond(int[] a, int n)
            {
                if ((uint)n >= (uint)a.Length) return -3;
                return a[n] + 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LeavesWhenLengthFirst(int[] a, int n)
            {
                if ((uint)a.Length <= (uint)n) return -4;
                return a[n] + 4;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long IndexMoved(int[] a, int n)
            {
                if ((uint)n < (uint)a.Length)
                {
                    n += 5;
                    return a[n];
                }
                return -5;
            }

            // The index moves in the block before the one that reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long IndexMovedBeforeTheAccess(int[] a, int n)
            {
                if ((uint)n < (uint)a.Length)
                {
                    var s = 0L;
                    n -= 3;
                    for (var i = 0; i < n; i++) s += i * s + 1;
                    return s + a[n];
                }
                return -6;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ArrayReplaced(int[] a, int[] b, int n)
            {
                if ((uint)n < (uint)a.Length)
                {
                    a = b;
                    return a[n];
                }
                return -7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ArrayReplacedBeforeTheAccess(int[] a, int[] b, int n)
            {
                if ((uint)n < (uint)a.Length)
                {
                    var s = 0L;
                    if (n != 1) a = b;
                    for (var i = 0; i < n; i++) s += i * s + 1;
                    return s + a[n];
                }
                return -8;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OtherArray(int[] a, int[] b, int n)
            {
                if ((uint)n < (uint)a.Length) return b[n];
                return -9;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OtherArrayOfTheSameLength(int[] a, int[] b, int n)
            {
                var c = (int[])a.Clone();
                if ((uint)n < (uint)a.Length)
                {
                    var s = (long)c[n];
                    c = b;
                    return s + c[n];
                }
                return -10;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OtherSide(int[] a, int n)
            {
                if ((uint)n < (uint)a.Length) return -11;
                return a[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long UpToTheLength(int[] a, int n)
            {
                if ((uint)n <= (uint)a.Length) return a[n];
                return -12;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LengthNotBeyond(int[] a, int n)
            {
                if ((uint)a.Length < (uint)n) return -13;
                return a[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Signed(int[] a, int n)
            {
                if (n < a.Length) return a[n];
                return -14;
            }

            // Only one of the two ways to the access passes the test.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Joined(int[] a, int n, bool tested)
            {
                if (tested)
                {
                    if ((uint)n >= (uint)a.Length) return -15;
                }
                return a[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ListCount(List<int> list, int[] b, int n)
            {
                if ((uint)n < (uint)list.Count) return b[n];
                return -16;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ArrayInAField(int[] a, int[] b, int n)
            {
                var holder = new Holder { Items = a };
                Keep(holder);
                var items = holder.Items;
                if ((uint)n < (uint)items.Length)
                {
                    holder.Size = n;
                    items[n] = 17;
                }
                return holder.Size + b.Length;
            }

            // The local still holds the array the test was about.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long FieldReplacedUnderAHeldArray(int[] a, int[] b, int n)
            {
                var holder = new Holder { Items = a };
                Keep(holder);
                var items = holder.Items;
                if ((uint)n < (uint)items.Length)
                {
                    holder.Items = b;
                    return items[n];
                }
                return -18;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long FieldReplaced(int[] a, int[] b, int n)
            {
                var holder = new Holder { Items = a };
                Keep(holder);
                if ((uint)n < (uint)holder.Items.Length)
                {
                    holder.Items = b;
                    return holder.Items[n];
                }
                return -19;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ByReference(int[] a, int[] b, int n)
            {
                if ((uint)n < (uint)a.Length)
                {
                    Replace(ref a, b);
                    return a[n];
                }
                return -20;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long IndexByReference(int[] a, int n)
            {
                if ((uint)n < (uint)a.Length)
                {
                    Move(ref n);
                    return a[n];
                }
                return -21;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long WhileInside(int[] a, int n, int step)
            {
                var s = 0L;
                while ((uint)n < (uint)a.Length)
                {
                    s = s * 3 + a[n];
                    n += step;
                }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long AfterTheLoop(int[] a, int n, int step)
            {
                var s = 0L;
                while ((uint)n < (uint)a.Length)
                {
                    s = s * 3 + a[n];
                    n += step;
                }
                return s + a[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ReadAgainAfterAStep(int[] a, int n)
            {
                var s = 0L;
                while ((uint)n < (uint)a.Length)
                {
                    s = s * 3 + a[n];
                    n++;
                    s = s * 3 + a[n];
                }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long NarrowedAfter(int[] a, int n)
            {
                if ((uint)n < (uint)a.Length) return a[(sbyte)(n * 40)];
                return -25;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long NarrowedBefore(int[] a, int n)
            {
                if ((uint)(byte)n < (uint)a.Length) return a[n];
                return -26;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long WideIndex(int[] a, long n)
            {
                if ((ulong)n < (ulong)a.Length) return a[n] + a[(int)n];
                return a[(int)n];
            }

            // Where an index has 32 bits, this one does not fit and throws as it is converted.
            private static long CutForTheTestOnEitherWidth(int[] a, long n)
            {
                try { return CutForTheTest(a, n); }
                catch (OverflowException) { throw new IndexOutOfRangeException(); }
            }

            // The test sees the index's low half only, and the access all of it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long CutForTheTest(int[] a, long n)
            {
                if ((uint)n < (uint)a.Length) return a[n];
                return -50;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long NextIndexTested(int[] a, int n)
            {
                if ((uint)(n + 1) < (uint)a.Length) return a[n];
                return -29;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long InATry(int[] a, int[] b, int n)
            {
                var s = 0L;
                try
                {
                    if ((uint)n < (uint)a.Length)
                    {
                        s = a[n];
                        a = b;
                        n++;
                        Keep(null);
                    }
                }
                finally
                {
                    s += a[n];
                }
                return s;
            }

            // The handler is reached from both sides of the test.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long InAHandler(int[] a, int n)
            {
                try
                {
                    if ((uint)n < (uint)a.Length) Fail(1);
                    Fail(2);
                    return 0;
                }
                catch (InvalidOperationException)
                {
                    return a[n];
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Pairs(Pair[] a, int n)
            {
                if ((uint)n >= (uint)a.Length) return -32;
                a[n].B++;
                return a[n].A * a[n].B;
            }

            // The store still checks what it stores.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Strings(object[] a, int n, object value)
            {
                if ((uint)n < (uint)a.Length) a[n] = value;
                var s = 0L;
                foreach (var x in a) s = s * 3 + x.GetHashCode() % 2 * 0 + ((string)x)[0];
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Bytes(byte[] a, int n)
            {
                if ((uint)n < (uint)a.Length) return a[n]++ * 5 + a[n];
                return -35;
            }

            // The length is the first array's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LengthStoredBefore(int[] a, int[] b, int n)
            {
                var length = a.Length;
                a = b;
                if ((uint)n < (uint)length) return a[n];
                return -37;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Added(int n)
            {
                var list = new List<int>();
                for (var i = 0; i < (n & 31); i++) if ((i & 3) != 2) list.Add(i * 7);
                var s = (long)list.Capacity;
                foreach (var x in list) s = s * 3 + x;
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Pushed(int n)
            {
                var holder = new Holder();
                for (var i = 0; i < (n & 31); i++) Push(holder, i * 5);
                var s = (long)holder.Version;
                for (var i = 0; i < holder.Size; i++) s = s * 3 + holder.Items[i];
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Push(Holder holder, int value)
            {
                holder.Version++;
                var items = holder.Items;
                var size = holder.Size;
                if ((uint)size < (uint)items.Length)
                {
                    holder.Size = size + 1;
                    items[size] = value;
                    return;
                }
                Array.Resize(ref holder.Items, size * 2 + 1);
                holder.Items[holder.Size++] = value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Small(int[] a, sbyte n)
            {
                if ((uint)n < (uint)a.Length) return a[n];
                return -40;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Native(int[] a, nuint n)
            {
                if (n < (nuint)a.Length) return a[n];
                return -41;
            }

            // Both arrays are tested, and only the first test holds for a read of the first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long TestedTwice(int[] a, int[] b, int n)
            {
                if ((uint)n >= (uint)a.Length) return -42;
                if ((uint)n >= (uint)b.Length) return a[n];
                return a[n] * 3 + b[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long IndexSwapped(int[] a, int n, int other)
            {
                if ((uint)other < (uint)a.Length) return a[n];
                return -43;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long IndexMovedInACatch(int[] a, int n, int reason)
            {
                if ((uint)n >= (uint)a.Length) return -44;
                try
                {
                    Fail(reason);
                }
                catch (InvalidOperationException)
                {
                    n += 5;
                }
                return a[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ArrayReplacedInACatch(int[] a, int[] b, int n, int reason)
            {
                if ((uint)n >= (uint)a.Length) return -45;
                try
                {
                    Fail(reason);
                }
                catch (InvalidOperationException)
                {
                    a = b;
                }
                return a[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long EnteredBehindTheTest(int[] a, int n)
            {
                if (n > 2) goto inside;
                if ((uint)n >= (uint)a.Length) return -46;
            inside:
                return a[n];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long IndexMovedByALambda(int[] a, int n)
            {
                Action move = () => n += 5;
                if ((uint)n < (uint)a.Length)
                {
                    move();
                    return a[n];
                }
                return -47;
            }

            // The test is about the array one way sets, and the access reads what either did.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ArrayFromEitherSide(int[] a, int[] b, int n, bool other)
            {
                int[] c;
                if (other)
                {
                    c = b;
                }
                else
                {
                    c = a;
                    if ((uint)n >= (uint)c.Length) return -48;
                }
                return c[n];
            }

            // The branch back enters behind the test with another index.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long SteppedBackIntoTheTestedSide(int[] a, int n)
            {
                var s = 0L;
                if ((uint)n >= (uint)a.Length) return -49;
            again:
                s = s * 3 + a[n];
                n += 2;
                if (s % 2 == 0 || n < 12) goto again;
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Keep(Holder? holder) => s_kept = holder;

            private static Holder? s_kept;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Replace(ref int[] a, int[] b) => a = b;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Move(ref int n) => n += 4;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fail(int reason)
            {
                if (reason != 0) throw new InvalidOperationException();
            }

            private static long Guard(Func<long> body)
            {
                try
                {
                    return body();
                }
                catch (IndexOutOfRangeException) { return -1001; }
                catch (NullReferenceException) { return -1002; }
                catch (ArrayTypeMismatchException) { return -1003; }
            }

            private static int[] Data(int length)
            {
                var data = new int[length];
                for (var i = 0; i < length; i++) data[i] = unchecked(i * 7919 - 1000);
                return data;
            }

            private static Pair[] Paired(int length)
            {
                var data = new Pair[length];
                for (var i = 0; i < length; i++) data[i] = new Pair { A = i * 31 - 77, B = i * 5000000000L + 3 };
                return data;
            }

            public static int Trace() => 0;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void GuardedAccessesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("UnsignedIndexGuards" + optimization, "NetWasm.Correctness.UnsignedIndexGuards", Source, [.. Enumerable.Range(0, 51)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // The accesses each method makes without a check. The others test another array, another index, the wrong side, or not on
    // every way to the access.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void OnlyWhatTheTestIsAboutGoesUnchecked(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("UnsignedIndexGuards" + optimization, Source);

        var program = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.UnsignedIndexGuards.EntryPoint", "Run", [], Optimization: optimization)).Program;

        // A method given an object its caller made is another copy of it.
        var methods = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.UnsignedIndexGuards.EntryPoint" &&
                method.Method.Definition.LoopTwinOf is null)
            .ToLookup(static method => method.Method.Definition.Name, static method => Unchecked(method.Body));
        string[] tested = ["Load", "Store", "LengthFirst", "LeavesWhenBeyond", "LeavesWhenLengthFirst", "IndexMoved", "IndexMovedBeforeTheAccess",
            "ArrayReplaced", "ArrayReplacedBeforeTheAccess", "OtherArray", "OtherArrayOfTheSameLength", "OtherSide", "UpToTheLength", "LengthNotBeyond",
            "Signed", "Joined", "ListCount", "ArrayInAField", "FieldReplacedUnderAHeldArray", "FieldReplaced", "ByReference", "IndexByReference",
            "WhileInside", "AfterTheLoop", "ReadAgainAfterAStep", "NarrowedAfter", "NarrowedBefore", "WideIndex", "CutForTheTest", "NextIndexTested", "InATry",
            "InAHandler", "Pairs", "Bytes", "LengthStoredBefore", "Push", "Small", "Native", "TestedTwice", "IndexSwapped", "IndexMovedInACatch",
            "ArrayReplacedInACatch", "EnteredBehindTheTest", "IndexMovedByALambda", "ArrayFromEitherSide", "SteppedBackIntoTheTestedSide"];
        Assert.All(tested, name => Assert.True(methods.Contains(name), name));
        var actual = string.Join(", ", tested
            .Select(name => (Name: name, Unchecked: string.Join(" or ", methods[name].Distinct().Order())))
            .Where(static method => method.Unchecked != "none").Select(static method => method.Name + " " + method.Unchecked));
        const string Expected = "Load all, Store all, LengthFirst all, LeavesWhenBeyond all, LeavesWhenLengthFirst all, ArrayInAField all, " +
            "FieldReplacedUnderAHeldArray all, WhileInside all, AfterTheLoop some, InATry some, Pairs all, Bytes all, Push some, Small all, TestedTwice all";
        Assert.True(Expected == actual, "unchecked: " + actual);
    }

    private static string Unchecked(CilMethodBody body)
    {
        var accesses = body.Instructions.Count(static instruction => instruction.Operation is
            CilOperation.LoadArrayElement or CilOperation.LoadArrayElementAddress or CilOperation.StoreArrayElement);
        var free = body.ArrayBoundsProof?.AccessOffsets.Count ?? 0;
        return free == 0 ? "none" : free == accesses ? "all" : "some";
    }
}

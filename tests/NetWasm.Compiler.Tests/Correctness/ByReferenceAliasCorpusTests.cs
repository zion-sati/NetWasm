// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Methods with a reference to a struct whose memory changes some other way while they run, against desktop .NET: through
// another reference, the object, array or static that holds it, a call, a delegate or a static constructor.
public sealed class ByReferenceAliasCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AReferenceSeesWhatIsStoredElsewhere(FinalWasmOptimization optimization) =>
        runner.Run(new("ByReferenceAliases", "NetWasm.Correctness.ByReferenceAliases", Source, [.. Enumerable.Range(0, 34)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.ByReferenceAliases;

        public struct Pair { public int A; public int B; }
        public struct Counter
        {
            public int A;
            public int B;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Store(ref int x, int value) { var before = A + B; x = value; return before * 100 + A * 10 + B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public readonly int Watch(int[] row) { var before = A + B; row[0] = 7; return before * 100 + A * 10 + B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Replace(ref Counter other) { var before = A + B; other.B = 8; return before * 100 + A * 10 + B; }
        }

        public struct Wide { public long A; public long B; }
        public struct Mixed { public int A; public int B; public long C; }
        [StructLayout(LayoutKind.Explicit)]
        public struct Lap { [FieldOffset(0)] public long Whole; [FieldOffset(0)] public int Low; [FieldOffset(4)] public int High; }
        public sealed class Box { public Pair P; }

        public struct Large { public long A; public long B; public long C; public long D; }

        // Its static constructor changes the struct the method that reads it has a reference to.
        public static class Late
        {
            public static readonly int Value;

            static Late()
            {
                Value = 3;
                EntryPoint.s_pair.B = 8;
            }
        }

        public static class EntryPoint
        {
            public static Pair s_pair;
            private static readonly int[] Data = { 3, 1, 4, 1, 5, 9, 2, 6 };

            public static int Trace() => 0;

            private static Pair Two() => new Pair { A = 1, B = 2 };

            public static int Run(int input)
            {
                switch (input)
                {
                    case 0: { var p = Two(); return RefInt(ref p, ref p.A, 5); }
                    case 1: { var p = Two(); return RefIntLoop(ref p, ref p.B, 6); }
                    case 2: { var w = new Wide { A = 1, B = 2 }; return (int)RefLong(ref w, ref w.B, 7); }
                    case 3: { var box = new Box { P = Two() }; return ClassField(ref box.P, box); }
                    case 4: { s_pair = Two(); return StaticField(ref s_pair); }
                    case 5: { Pair[] row = { Two() }; return ArrayField(ref row[0], row); }
                    case 6: { Pair[] row = { Two() }; return ArrayWhole(ref row[0], row); }
                    case 7: { var p = Two(); return SpanStore(ref p, MemoryMarshal.CreateSpan(ref p.A, 2)); }
                    case 8: { var p = Two(); return InInt(in p, ref p.A, 5); }
                    case 9: { var p = Two(); return ReadBack(ref p, ref p.A); }
                    case 10: { var lap = new Lap { Whole = 0x100000002 }; var sum = Overlap(ref lap, 9); return (int)(sum ^ sum >> 32); }
                    case 11: { var m = new Mixed { A = 1, B = 2, C = 3 }; return (int)MixedStore(ref m, ref m.C); }
                    case 12: { var p = Two(); return WholeStore(ref p, new Pair { A = 7, B = 8 }); }
                    case 13: { var p = new Pair { A = 0, B = 2 }; return Index(ref p, ref p.A, Data); }
                    case 14: { s_pair = Two(); return Constructor(ref s_pair); }
                    case 15: { var p = Two(); return Exchange(ref p, ref p.A); }
                    case 16: { var w = new Wide { A = 1, B = 2 }; return Clear(ref Unsafe.As<Wide, Pair>(ref w), ref w); }
                    case 17: { var p = Two(); return ValueAndReference(p, ref p); }
                    case 18: { var p = new Large { A = 1, B = 2, C = 3, D = 4 }; return (int)LargeValueAndReference(p, ref p); }
                    case 19: { var p = new Large { A = 1, B = 2, C = 3, D = 4 }; p = Turned(ref p); return (int)(p.A * 1000 + p.B * 100 + p.C * 10 + p.D); }
                    case 20: { var p = Two(); p = Swapped(ref p); return p.A * 10 + p.B; }
                    case 21: { var c = new Counter { A = 1, B = 2 }; return c.Store(ref c.B, 6); }
                    case 22: { int[] row = { 1, 2 }; return Unsafe.As<int, Counter>(ref row[0]).Watch(row); }
                    case 23: { var c = new Counter { A = 1, B = 2 }; return c.Replace(ref c); }
                    case 24: { var p = Two(); return Out(ref p, out p.B); }
                    case 25: { var p = Two(); return OutWhole(out p, ref p.A); }
                    case 26: { s_pair = Two(); return ReturnedReference(ref s_pair); }
                    case 27: { var p = Two(); return LocalReference(ref p); }
                    case 28: { s_pair = Two(); return Delegate(ref s_pair, () => s_pair.A = 5); }
                    case 29: { s_pair = Two(); return FunctionPointer(ref s_pair, 5); }
                    case 30: { s_pair = Two(); var sum = 0; foreach (var part in Parts()) { sum = sum * 10 + part; s_pair.A += 3; } return sum; }
                    case 31: { s_pair = Two(); var task = Await(); return task.GetAwaiter().GetResult(); }
                    case 32: { var p = Two(); return InLoop(ref p, ref p, 5); }
                    default: { Pair[,] grid = { { Two() } }; return GridField(ref grid[0, 0], grid); }
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RefInt(ref Pair p, ref int x, int value) { var before = p.A + p.B; x = value; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RefIntLoop(ref Pair p, ref int x, int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++) { sum += p.A * 3 + p.B; x += i; p.A += p.B; }
                return sum * 100 + p.A + p.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long RefLong(ref Wide p, ref long x, long value) { var before = p.A + p.B; x = value; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ClassField(ref Pair p, Box box) { var before = p.A + p.B; box.P.A = 7; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StaticField(ref Pair p) { var before = p.A + p.B; s_pair.B = 8; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArrayField(ref Pair p, Pair[] row) { var before = p.A + p.B; row[0].A = 9; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArrayWhole(ref Pair p, Pair[] row) { var before = p.A + p.B; row[0] = new Pair { A = 4, B = 5 }; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpanStore(ref Pair p, Span<int> s) { var before = p.A + p.B; s[1] = 6; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InInt(in Pair p, ref int x, int value) { var before = p.A + p.B; x = value; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadBack(ref Pair p, ref int x) { var before = p.A + p.B; p.A = 6; var seen = x; x = 3; return before * 1000 + seen * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Overlap(ref Lap p, int value) { var before = p.Whole; p.High = value; var after = p.Whole; p.Low = 1; return before + after * 3 + p.Whole + p.High; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long MixedStore(ref Mixed p, ref long x) { var before = p.A + p.B + p.C; x = 50; return before * 1000 + p.A + p.B + p.C; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WholeStore(ref Pair p, Pair value) { var before = p.A + p.B; p = value; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Index(ref Pair p, ref int x, int[] data) { var sum = p.A + p.B; if ((uint)p.A < (uint)data.Length) { x = 5; sum += data[p.A] * 10; } return sum + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Constructor(ref Pair p)
            {
                var before = p.A + p.B;
                var made = Late.Value;
                return before * 100 + p.A * 10 + p.B + made;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Exchange(ref Pair p, ref int x)
            {
                var before = p.A + p.B;
                System.Threading.Interlocked.CompareExchange(ref x, 6, 1);
                return before * 100 + p.A * 10 + p.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Clear(ref Pair p, ref Wide seen)
            {
                var before = p.A + p.B;
                seen = default;
                return before * 100 + p.A * 10 + p.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ValueAndReference(Pair value, ref Pair p) { p.A = 7; p.B = 8; return value.A * 1000 + value.B * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LargeValueAndReference(Large value, ref Large p) { p.A = 7; p.D = 8; return value.A * 1000 + value.D * 100 + p.A * 10 + p.D; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Large Turned(ref Large p) => new Large { A = p.D, B = p.C, C = p.B, D = p.A };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair Swapped(ref Pair p) => new Pair { A = p.B, B = p.A };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Out(ref Pair p, out int x) { var before = p.A + p.B; x = 6; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OutWhole(out Pair p, ref int x) { p.A = 3; p.B = 4; var before = p.A + p.B; x = 5; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref Pair Shared() => ref s_pair;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReturnedReference(ref Pair p) { var before = p.A + p.B; Shared().A = 5; return before * 100 + p.A * 10 + p.B; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LocalReference(ref Pair p)
            {
                ref var other = ref p;
                ref var part = ref other.B;
                var before = p.A + p.B;
                other.A = 5;
                part = 6;
                return before * 100 + p.A * 10 + p.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Delegate(ref Pair p, Action store) { var before = p.A + p.B; store(); return before * 100 + p.A * 10 + p.B; }

            private static void SetShared(int value) => s_pair.A = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static unsafe int FunctionPointer(ref Pair p, int value)
            {
                delegate*<int, void> store = &SetShared;
                var before = p.A + p.B;
                store(value);
                return before * 100 + p.A * 10 + p.B;
            }

            private static IEnumerable<int> Parts()
            {
                yield return s_pair.A + s_pair.B;
                yield return s_pair.A;
                yield return s_pair.A + s_pair.B;
            }

            private static async Task<int> Await()
            {
                var before = Sum(ref s_pair);
                await Change();
                return before * 100 + Sum(ref s_pair);
            }

            private static async Task Change()
            {
                s_pair.A = 5;
                await Task.CompletedTask;
                s_pair.B = 6;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(ref Pair p) => p.A * 10 + p.B + (p.A - p.B) * 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InLoop(ref Pair p, ref Pair other, int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++) { sum = sum * 2 + p.A + p.B; other.A = i; other.B += p.A; }
                return sum * 100 + p.A + p.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int GridField(ref Pair p, Pair[,] grid) { var before = p.A + p.B; grid[0, 0] = new Pair { A = 6, B = 7 }; return before * 100 + p.A * 10 + p.B; }
        }
        """;
}

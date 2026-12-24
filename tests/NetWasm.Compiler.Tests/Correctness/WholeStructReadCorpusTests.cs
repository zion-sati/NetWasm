// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A struct local or argument read whole whose field is read only after a write to it keeps the value it was read with:
// the write is an inlined callee's field store, clear, whole store or Unsafe.As view through the struct's address or a
// ref local holding it, a store of another value into the local, a write to a nested struct's field or to a two-float
// struct's lane, and the struct is a local or an argument. With nothing written between, the field read reads the field
// as it is. Each case's result is desktop's, in Debug CIL as in Release, where the whole read and its field read sit on
// the stack around the write and the local splits into a local per field.
public sealed class WholeStructReadCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AWholeReadKeepsItsValuePastAWrite(FinalWasmOptimization optimization) =>
        runner.Run(new("WholeStructReadCorpus", "NetWasm.Correctness.WholeStructRead", Source, [0, 1, 2, 3, 4, 5, 6, 7, 8, 9])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.WholeStructRead;

            public struct Big
            {
                public long A;
                public long B;
                public long C;
                public long D;
            }

            public struct Lanes
            {
                public float X;
                public float Y;
            }

            public struct Outer
            {
                public Big In;
                public long K;
            }

            public static class EntryPoint
            {
                public static int Trace() => 0;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long Fill(ref Big b, long v)
                {
                    b.A = v;
                    b.B = v + 1;
                    return 2;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long Clear(ref Big b)
                {
                    b = default;
                    return 3;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long ViewWrite(ref Big b, long v)
                {
                    Unsafe.As<Big, long>(ref b) = v;
                    return 4;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long Assign(ref Big b, Big other)
                {
                    b = other;
                    return 5;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static float Mix(ref Lanes l, int v)
                {
                    l.X = v;
                    l.Y = v + 2;
                    return 6;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long FillInner(ref Outer o, long v)
                {
                    o.In.A = v;
                    o.K = v + 1;
                    return 7;
                }

                public static int Run(int input) => input switch
                {
                    0 => WriteSelf(input),
                    1 => ClearSelf(input),
                    2 => ViewSelf(input),
                    3 => AssignSelf(input),
                    4 => ReplaceSelf(input),
                    5 => LanesSelf(input),
                    6 => ArgumentSelf(new Big { A = input + 1, B = 2 }, input),
                    7 => NestedSelf(input),
                    8 => ThroughRefLocal(input),
                    _ => WriteOther(input),
                };

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WriteSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big y;
                    long s;
                    (y, s) = (t, Fill(ref t, input + 40));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ClearSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big y;
                    long s;
                    (y, s) = (t, Clear(ref t));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ViewSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big y;
                    long s;
                    (y, s) = (t, ViewWrite(ref t, input + 60));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int AssignSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    var u = new Big { A = input + 70, B = 9 };
                    Big y;
                    long s;
                    (y, s) = (t, Assign(ref t, u));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                // The local itself stored between the whole read and the read of its copy's field.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ReplaceSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    var u = new Big { A = input + 80, B = 9 };
                    Big y;
                    (y, t) = (t, u);
                    return (int)(y.A * 10000 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int LanesSelf(int input)
                {
                    Lanes t = default;
                    t.X = input + 1;
                    t.Y = 3;
                    Lanes y;
                    float s;
                    (y, s) = (t, Mix(ref t, input + 20));
                    return (int)(y.X * 10000 + y.Y * 1000 + s * 10 + t.X);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ArgumentSelf(Big a, int input)
                {
                    Big y;
                    long s;
                    (y, s) = (a, Fill(ref a, input + 40));
                    return (int)(y.A * 10000 + s * 100 + a.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int NestedSelf(int input)
                {
                    Outer o = default;
                    o.In.A = input + 1;
                    o.K = 2;
                    Outer y;
                    long s;
                    (y, s) = (o, FillInner(ref o, input + 50));
                    return (int)(y.In.A * 10000 + y.K * 1000 + s * 100 + o.In.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ThroughRefLocal(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    ref var r = ref t;
                    Big y;
                    long s;
                    (y, s) = (t, Fill(ref r, input + 40));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                // Nothing written to the read local: another local is.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WriteOther(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big u = default;
                    Big y;
                    long s;
                    (y, s) = (t, Fill(ref u, input + 40));
                    return (int)(y.A * 10000 + s * 100 + u.A);
                }
            }
            """;
}

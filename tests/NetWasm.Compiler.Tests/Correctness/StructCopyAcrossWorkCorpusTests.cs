// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A struct copy whose load and store an inlined call's argument spill separates, with a later argument's evaluation
// between (StructLocalScalarReplacer copies field by field at the store when nothing between writes the source): a
// write to the source between, through a by-reference local holding its address, a field's or an inner struct's, or a
// clear through one, leaves the copy the value loaded before it; a call between leaves it alone; and a collection
// between, from an allocating call, keeps a copied span's array alive and its reference current.
public sealed class StructCopyAcrossWorkCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ACopyStoresTheValueItLoadedWhateverRunsBetween() =>
        runner.Run(new(
            "StructCopyAcrossWorkCorpus",
            "NetWasm.Correctness.StructCopyAcrossWork",
            Source,
            [0, 1, 2, 3, 4, 5, 6])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            Optimization = FinalWasmOptimization.O3,
        });

    private const string Source = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.StructCopyAcrossWork;

            public struct Pair { public int X; public int Y; }

            public struct Outer { public Pair P; public int C; }

            public static class EntryPoint
            {
                private static readonly object[] Sink = new object[8];

                public static int Trace() => 0;

                public static int Run(int input) => input switch
                {
                    0 => ThroughHolder(input + 7),
                    1 => ThroughFieldHolder(input + 7),
                    2 => ClearedThroughHolder(input + 7),
                    3 => ThroughInnerHolder(input + 7),
                    4 => Direct(input + 7),
                    5 => CallBetween(input + 7),
                    _ => SpanAcrossCollection(input),
                };

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static int Use(Pair pair, int value) => pair.X * 1000 + pair.Y * 10 + value;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static int UseOuter(Outer outer, int value) =>
                    outer.P.X * 10000 + outer.P.Y * 100 + outer.C * 10 + value;

                private static int ThroughHolder(int seed)
                {
                    var pair = new Pair { X = seed, Y = 3 };
                    ref var held = ref pair;
                    return Use(pair, held.X++) * 7 + pair.X;
                }

                private static int ThroughFieldHolder(int seed)
                {
                    var pair = new Pair { X = seed, Y = 3 };
                    ref var x = ref pair.X;
                    return Use(pair, x += 5) * 7 + pair.X;
                }

                private static int ClearedThroughHolder(int seed)
                {
                    var pair = new Pair { X = seed, Y = 3 };
                    ref var held = ref pair;
                    return Use(pair, Clear(ref held)) * 7 + pair.X + pair.Y;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static int Clear(ref Pair pair)
                {
                    pair = default;
                    return 9;
                }

                private static int ThroughInnerHolder(int seed)
                {
                    var outer = new Outer { P = new Pair { X = seed, Y = 4 }, C = 2 };
                    ref var inner = ref outer.P;
                    return UseOuter(outer, inner.Y++) * 3 + outer.P.Y;
                }

                private static int Direct(int seed)
                {
                    var pair = new Pair { X = seed, Y = 3 };
                    return Use(pair, pair.X++) * 7 + pair.X;
                }

                private static int CallBetween(int seed)
                {
                    var pair = new Pair { X = seed, Y = 3 };
                    return Use(pair, Compute(seed)) * 7 + pair.X;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Compute(int seed) => seed * 13 + 1;

                // The span's array is reachable only through the span while the call between allocates.
                private static int SpanAcrossCollection(int seed)
                {
                    var span = new int[24 + seed].AsSpan();
                    for (var i = 0; i < span.Length; i++) span[i] = i * 3 + seed;
                    return Sum(span, Allocate(seed));
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static int Sum(Span<int> values, int extra)
                {
                    var sum = extra;
                    foreach (var value in values) sum = sum * 31 + value;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Allocate(int seed)
                {
                    var total = 0;
                    for (var i = 0; i < 64; i++)
                    {
                        var array = new int[32 + i + seed];
                        Sink[i & 7] = array;
                        total += array.Length;
                    }
                    return total;
                }
            }
            """;
}

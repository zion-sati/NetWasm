// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Counted array loops whose step Roslyn keeps as written: i = 1 + i and i = i - -1 step by one, the shape the array
// passes drop bounds checks from and unroll; i = i + -1 and i = i - 1 step down from zero, so the second element read
// is a[-1] and throws, and an unsigned guard ends them instead. Every length from 0 matches desktop.
public sealed class CountedLoopStepFormCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.CountedLoopSteps;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 19; size++)
                {
                    var data = Data(size, input);
                    hash = unchecked(hash * 31 + input switch
                    {
                        0 => ConstantFirst(data),
                        1 => MinusMinusOne(data),
                        2 => Lookahead(data),
                        3 => Guard(() => PlusMinusOne(data)),
                        4 => Guard(() => MinusOne(data)),
                        5 => UnsignedDown(data),
                        _ => throw new ArgumentOutOfRangeException(nameof(input)),
                    });
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ConstantFirst(int[] data)
            {
                var sum = 0;
                for (var i = 0; i < data.Length; i = 1 + i) sum = unchecked(sum * 7 + data[i]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MinusMinusOne(int[] data)
            {
                var sum = 0;
                for (var i = 0; i < data.Length; i = i - -1) sum = unchecked(sum * 5 + (data[i] ^ i));
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lookahead(int[] data)
            {
                var sum = 0;
                for (var i = 0; i + 2 < data.Length; i = 1 + i) sum = unchecked(sum * 3 + data[i + 2] - data[i]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PlusMinusOne(int[] data)
            {
                var sum = 0;
                for (var i = 0; i < data.Length; i = i + -1) sum += data[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int MinusOne(int[] data)
            {
                var sum = 0;
                for (var i = 0; i < data.Length; i = i - 1) sum += data[i];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnsignedDown(int[] data)
            {
                var sum = 0;
                for (var i = 0; (uint)i < (uint)data.Length; i = i + -1) sum += data[i] + 1;
                return sum;
            }

            private static int Guard(Func<int> run)
            {
                try { return run(); }
                catch (IndexOutOfRangeException) { return -3; }
            }

            private static int[] Data(int size, int seed)
            {
                var data = new int[size];
                for (var i = 0; i < size; i++) data[i] = i * 7919 - 1000 + seed;
                return data;
            }

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void CountedLoopStepFormsMatchDesktop() =>
        runner.Run(new(
            "CountedLoopStepFormCorpus",
            "NetWasm.Correctness.CountedLoopSteps",
            Source,
            [0, 1, 2, 3, 4, 5])
        {
            Optimization = FinalWasmOptimization.O3,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });
}

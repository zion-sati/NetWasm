// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// A counted loop guarded by `i - 1 < n` that reads two before its counter from a start of 1, so its first read is below
// the array and throws. Element range versioning must not read `- 1, n` as the counter's bound: copied into the range
// test, that tail could cancel the failed test of the lowest read and let the loop run without bounds checks. Each size
// from 0 to 8 runs with a bound below, at and past the array's length, and the results are desktop .NET 11's. Its own
// module: a guard that leaves the copied test unbalanced fails the whole program's compile, which would hide this one.
public sealed class ElementRangeOffsetGuardCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ElementRangeOffsetGuard;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 8; size++)
                {
                    var values = new int[size];
                    for (var index = 0; index < size; index++) values[index] = index * 7919 + input;
                    int value;
                    try
                    {
                        value = BelowTheStart(values, size % 3 + input);
                    }
                    catch (IndexOutOfRangeException)
                    {
                        value = -1;
                    }
                    hash = unchecked(hash * 31 + value);
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BelowTheStart(int[] values, int n)
            {
                var sum = 0;
                for (var i = 1; i - 1 < n; i++) sum = unchecked(sum * 31 + values[i - 2]);
                return sum;
            }

            public static int Trace() => 0;
        }
        """;

    public static TheoryData<FinalWasmOptimization> Levels() =>
        [FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    [Theory]
    [MemberData(nameof(Levels))]
    public void AnOffsetGuardKeepsTheBoundsChecks(FinalWasmOptimization level) =>
        runner.Run(new(
            $"ElementRangeOffsetGuardCorpus{level}",
            "NetWasm.Correctness.ElementRangeOffsetGuard",
            Source,
            [0, 1, 2, 5])
        {
            Optimization = level,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A short loop whose body may leave it, after a loop that holds an array loop and returns from its middle. Unrolled, the
// short loop's last test goes to the same place either way, inside an arm of the test before it, and the first loop
// takes the structurer that places blocks by labels. The outer loop's form, its exit and the short loop's form vary, at
// every preset against desktop.
public sealed class LoopAfterLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AShortLoopAfterALoopThatReturnsRuns(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopAfterLoopCorpus" + optimization,
            "NetWasm.Correctness.LoopAfterLoop",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LoopAfterLoop;

            public static class EntryPoint
            {
                private static int _left;
                private static int _mode;
                private static int _closed;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool More() => --_left > 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int DoReturn(int[] values)
                {
                    var sum = 0;
                    do { foreach (var value in values) sum += value; if (!More()) return 100; } while (_mode > 2);
                    for (var index = 0; index < 2; index++) if (!More()) break;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ForReturn(int[] values)
                {
                    var sum = 0;
                    for (var pass = 0; pass < 3; pass++) { foreach (var value in values) sum += value; if (!More()) return 100; }
                    for (var index = 0; index < 3; index++) if (!More()) break;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WhileThrow(int[] values)
                {
                    var sum = 0;
                    var pass = 0;
                    while (pass <= _mode) { pass++; foreach (var value in values) sum += value; if (!More()) throw new InvalidOperationException(); }
                    var index = 0;
                    do { if (!More()) break; } while (++index < 2);
                    return sum + index;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int DoContinue(int[] values)
                {
                    var sum = 0;
                    do { foreach (var value in values) sum += value; if (!More()) continue; sum++; } while (_mode > 2);
                    for (var index = 0; index < 2; index++) { if (!More()) return sum; sum += index; }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int InTry(int[] values)
                {
                    var sum = 0;
                    try
                    {
                        do { foreach (var value in values) sum += value; if (!More()) return 100; } while (_mode > 2);
                        for (var index = 0; index < 2; index++) if (!More()) break;
                    }
                    finally { _closed++; }
                    return sum;
                }

                private static int Hash(Func<int[], int> method)
                {
                    var hash = 17;
                    var values = new int[] { 1, 2, 3 };
                    for (var left = 1; left < 7; left++)
                    {
                        for (var mode = 0; mode < 2; mode++)
                        {
                            _left = left;
                            _mode = mode;
                            int result;
                            try { result = method(values); }
                            catch (InvalidOperationException) { result = -9; }
                            hash = unchecked((hash * 31 + result) * 31 + _left + _closed);
                        }
                    }
                    return hash;
                }

                public static int Run(int input) => input switch
                {
                    0 => Hash(DoReturn),
                    1 => Hash(ForReturn),
                    2 => Hash(WhileThrow),
                    3 => Hash(DoContinue),
                    _ => Hash(InTry),
                };

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3, 4])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });
}

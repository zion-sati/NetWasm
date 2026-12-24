// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that only a catch leads to: the try before the loop always throws, or the loop is the copy of a finally that runs
// on the way out of a catch. Also loops that start with a try straight after another protected block, a finally with a
// loop before a loop that starts with a try, and a finally that only throws. The loop's form, the exception handling
// around it and what the catch does vary, at every preset against desktop.
public sealed class LoopEnteredFromHandlerCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALoopOnlyACatchLeadsToRuns(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopEnteredFromHandlerCorpus" + optimization,
            "NetWasm.Correctness.LoopEnteredFromHandler",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LoopEnteredFromHandler;

            public static class EntryPoint
            {
                private static int _left;
                private static int _mode;
                private static readonly object _gate = new();
                private static int _closed;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool More() => --_left > 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int InFinallyAfterReturn()
                {
                    try { _mode++; }
                    catch { return 5; }
                    finally { while (true) { _closed++; if (!More()) break; } }
                    return More() ? 1 : 2;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int InFinallyAfterThrow(int[] values)
                {
                    try { values[_mode + 5]++; return 4; }
                    catch (IndexOutOfRangeException) { return 5; }
                    finally { do { _closed++; } while (More()); }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int EndlessUnlessStopped(bool stop)
                {
                    try
                    {
                        if (stop) return 3;
                        try { throw new InvalidOperationException(); }
                        catch { }
                        while (true) { _closed++; if (!More()) throw new FormatException(); }
                    }
                    finally { _mode++; }
                }

                // The loop never ends, so only the path that skips it runs.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Endless(bool stop)
                {
                    try
                    {
                        if (stop) return 3;
                        try { throw new InvalidOperationException(); }
                        catch { }
                        while (true) ;
                    }
                    finally { _mode++; }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ForAfterThrow(int[] values)
                {
                    var sum = 0;
                    try { throw new InvalidOperationException(); }
                    catch (InvalidOperationException) { sum = 10; }
                    for (var index = 0; index < values.Length; index++) { sum += values[index]; if (!More()) return sum; }
                    return -sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WhileAfterFilter()
                {
                    var sum = 0;
                    try { throw new InvalidOperationException(); }
                    catch (InvalidOperationException) when (_mode >= 0) { sum = 20; }
                    while (More()) { sum++; if (sum > 23) break; }
                    return sum;
                }

                // Two catches lead to the loop, and a try inside it leaves to its next pass.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TwoCatchesAndATryInside()
                {
                    var sum = 0;
                    try { if (_mode > 0) throw new InvalidOperationException(); throw new FormatException(); }
                    catch (InvalidOperationException) { sum = 1; }
                    catch (FormatException) { sum = 2; }
                    do
                    {
                        try { if (More()) throw new InvalidOperationException(); sum += 100; }
                        catch (InvalidOperationException) { sum += 3; continue; }
                        sum += 1000;
                    }
                    while (_left > 0);
                    return sum;
                }

                // The catch goes round the outer loop to the loop after it.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int InsideALoop()
                {
                    var sum = 0;
                    for (var pass = 0; pass < 2; pass++)
                    {
                        try { throw new InvalidOperationException(); }
                        catch (InvalidOperationException) { sum += 7; }
                        while (true) { sum++; if (!More()) break; if (sum > 40) return sum; }
                    }
                    return sum;
                }

                // The next three follow a protected block that can also finish normally with a loop that starts with one.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int DoAfterATry()
                {
                    var sum = 0;
                    try { if (_mode > 0) throw new InvalidOperationException(); sum = 5; }
                    catch (InvalidOperationException) { sum = 1; }
                    do
                    {
                        try { if (More()) throw new InvalidOperationException(); sum += 100; }
                        catch (InvalidOperationException) { sum += 3; }
                        sum += 1000;
                    }
                    while (More());
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int EndlessAfterALock()
                {
                    var sum = 0;
                    lock (_gate) { sum = _mode + 5; }
                    while (true)
                    {
                        try { if (More()) throw new InvalidOperationException(); sum += 100; }
                        catch (InvalidOperationException) { sum += 3; }
                        if (!More()) break;
                    }
                    return sum;
                }

                // The first protected block is in the loop around both, so its code goes on in that loop.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BothInALoop()
                {
                    var sum = 0;
                    for (var pass = 0; pass < 3; pass++)
                    {
                        try { if (More()) continue; sum += 5; }
                        finally { _closed++; }
                        do
                        {
                            try { if (More()) throw new InvalidOperationException(); if (_mode > 0) break; sum += 100; }
                            catch (InvalidOperationException) { sum += 3; }
                        }
                        while (More());
                        sum += 1000;
                    }
                    return sum;
                }

                // Each pass runs a finally with a loop, then a loop that starts with a try whose catch leaves for its test.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int AFinallyWithALoopThenALoop()
                {
                    var sum = 0;
                    for (var pass = 0; pass < 2; pass++)
                    {
                        try { sum += _mode; }
                        finally { do { _closed++; } while (_closed % 3 != 0); }
                        do
                        {
                            try { if (More()) throw new InvalidOperationException(); sum += 100; }
                            catch (InvalidOperationException) { sum += 3; }
                        }
                        while (More());
                    }
                    return sum;
                }

                // Only an exception ends the loop, so the finally has no end of its own.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int AFinallyThatOnlyThrows()
                {
                    try { _mode++; }
                    finally { while (true) { _closed++; if (!More()) throw new FormatException(); } }
                }

                public static int Run(int input)
                {
                    var hash = 17;
                    var values = new int[] { 1, 2, 3 };
                    for (var left = 1; left < 6; left++)
                    {
                        for (var mode = 0; mode < 2; mode++)
                        {
                            _left = left;
                            _mode = mode;
                            int result;
                            try
                            {
                                result = input switch
                                {
                                    0 => InFinallyAfterReturn(),
                                    1 => InFinallyAfterThrow(values),
                                    2 => EndlessUnlessStopped(left == 3),
                                    3 => Endless(true),
                                    4 => ForAfterThrow(values),
                                    5 => WhileAfterFilter(),
                                    6 => TwoCatchesAndATryInside(),
                                    7 => InsideALoop(),
                                    8 => DoAfterATry(),
                                    9 => EndlessAfterALock(),
                                    10 => BothInALoop(),
                                    11 => AFinallyWithALoopThenALoop(),
                                    _ => AFinallyThatOnlyThrows(),
                                };
                            }
                            catch (FormatException) { result = -9; }
                            hash = unchecked(((hash * 31 + result) * 31 + _left) * 31 + _closed + _mode);
                        }
                    }
                    return hash;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Where a loop goes on to its next pass when every protected block in it ends at one shared block: a test that also leaves
// the loop, or the test of an inner loop. At every preset against desktop.
public sealed class LoopContinuePointCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALoopGoesOnFromTheBlockItsProtectedBlocksShare(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopContinuePointCorpus" + optimization,
            "NetWasm.Correctness.LoopContinuePoint",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LoopContinuePoint;

            public static class EntryPoint
            {
                private static int _left;
                private static int _mode;
                private static readonly object _gate = new();
                private static int _closed;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool More() => --_left > 0;

                // The next three leave their protected blocks to a test at the loop's end that also leaves the loop.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BreakThenATestAtTheEnd()
                {
                    var sum = 0;
                    do
                    {
                        if (!More()) break;
                        try { if ((_left & 1) == _mode) throw new InvalidOperationException(); sum += 100; }
                        catch (InvalidOperationException) { sum += 3; }
                        finally { _closed++; }
                    }
                    while (_left > 1);
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BreakThenATestAtTheEndInAFinally()
                {
                    var before = _closed;
                    try { _mode++; }
                    finally
                    {
                        do
                        {
                            if (!More()) break;
                            try { if ((_left & 1) == 0) throw new InvalidOperationException(); _closed += 100; }
                            catch (InvalidOperationException) { _closed += 3; }
                            try { if ((_left & 1) == 1) throw new InvalidOperationException(); _closed += 200; }
                            catch (InvalidOperationException) { _closed += 5; }
                        }
                        while (_left > 1);
                    }
                    return _closed - before;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ContinuesThenABreakWithCodeAtTheEnd()
                {
                    var sum = 0;
                    while (More())
                    {
                        try { if (_left == 3) continue; if (_left == 2) throw new InvalidOperationException(); sum += 100; }
                        catch (InvalidOperationException) { sum += 3; }
                        finally { _closed++; }
                        if (_left == _mode) { sum += 7; break; }
                        sum += 11;
                    }
                    return sum;
                }

                // The next two leave them to the test of an inner loop, which is entered at its top.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ALockThenALoopWithALockInALoop()
                {
                    var sum = 0;
                    for (var pass = 0; pass < 3; pass++)
                    {
                        lock (_gate) { sum += _mode + 5; }
                        do { lock (_gate) { sum += 100; } } while (More());
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int AFinallyThenALoopWithAFinally()
                {
                    var sum = 0;
                    do
                    {
                        try { sum += 5; }
                        finally { _closed++; }
                        do
                        {
                            try { if (More()) throw new InvalidOperationException(); sum += 100; }
                            catch (InvalidOperationException) { sum += 3; }
                            finally { _closed += 7; }
                        }
                        while (More());
                        if (_left == _mode) break;
                    }
                    while (More());
                    return sum;
                }

                // The inner loop starts at the test the first try leads to, so the outer loop may go on there.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ATryThenALoopThatTestsFirst()
                {
                    var sum = 0;
                    for (var pass = 0; pass < 3; pass++)
                    {
                        try { if ((_left & 1) == _mode) throw new InvalidOperationException(); sum += 5; }
                        catch (InvalidOperationException) { sum += 3; }
                        while (More()) { lock (_gate) { sum += 100; } }
                    }
                    return sum;
                }

                public static int Run(int input)
                {
                    var hash = 17;
                    for (var left = 1; left < 8; left++)
                    {
                        for (var mode = 0; mode < 2; mode++)
                        {
                            _left = left;
                            _mode = mode;
                            var result = input switch
                            {
                                0 => BreakThenATestAtTheEnd(),
                                1 => BreakThenATestAtTheEndInAFinally(),
                                2 => ContinuesThenABreakWithCodeAtTheEnd(),
                                3 => ALockThenALoopWithALockInALoop(),
                                4 => AFinallyThenALoopWithAFinally(),
                                _ => ATryThenALoopThatTestsFirst(),
                            };
                            hash = unchecked(((hash * 31 + result) * 31 + _left) * 31 + _closed + _mode);
                        }
                    }
                    return hash;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3, 4, 5])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });
}

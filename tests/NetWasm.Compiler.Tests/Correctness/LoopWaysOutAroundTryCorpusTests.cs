// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that a return, a goto or a break leaves, beside, around or inside a protected block or a handler, at every preset against desktop.
public sealed class LoopWaysOutAroundTryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void EachWayOutReachesItsCode(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopWaysOutAroundTryCorpus" + optimization,
            "NetWasm.Correctness.LoopWaysOutAroundTry",
            """
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LoopWaysOutAroundTry;

            public static class EntryPoint
            {
                private static int _log;
                private static int _steps;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Log(int value) => _log = unchecked(_log * 7 + value);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool More(int modulus) { Log(1); return ++_steps % modulus != 0; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Work(int value)
                {
                    Log(value);
                    if (_steps % 5 == 3) throw new InvalidOperationException();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ReturnsThenATry(List<int> items, int last)
                {
                    foreach (var item in items) { if (item == last) break; if (!More(4)) return; Log(item); }
                    try { Work(2); } catch (InvalidOperationException) { Log(3); }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ReturnsAfterATry(List<int> items, int last)
                {
                    try
                    {
                        try { Work(4); } catch (InvalidOperationException) { Log(5); }
                        foreach (var item in items) { if (item == last) break; if (!More(4)) return; Log(item); }
                    }
                    catch (FormatException) { Log(6); }
                    Log(7);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void OutOfBothLoops(int count)
                {
                    for (var pass = 0; pass < 2; pass++)
                    {
                        try
                        {
                            for (var i = 0; i < count; i++) { while (More(5)) { if (!More(3)) goto Out; Log(8); } }
                            Out:
                            Log(9);
                            try { Work(10); } finally { Log(11); }
                        }
                        catch (InvalidOperationException) { Log(12); continue; }
                        Log(13);
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void OutOfBothLoopsPastATry(int count)
                {
                    for (var i = 0; i < count; i++)
                    {
                        while (More(5)) { if (!More(3)) goto Out; Log(14); }
                        try { Log(15); if (!More(4)) return; } finally { Log(16); }
                    }
                    Out:
                    Log(17);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void OutOfATryInsideACatch(List<int> items, int last)
                {
                    try { throw new FormatException(); }
                    catch (FormatException)
                    {
                        foreach (var item in items)
                        {
                            try { Work(18); if (item == last) break; Log(item); }
                            catch (InvalidOperationException) { if (!More(3)) break; Log(19); }
                        }
                        Log(20);
                    }
                    Log(21);
                }

                public static int Run(int input)
                {
                    _log = 1;
                    _steps = input;
                    for (var pass = 0; pass < 5; pass++)
                    {
                        ReturnsThenATry([3, pass, 5], 4);
                        ReturnsAfterATry([3, pass, 5], 2);
                        OutOfBothLoops(pass);
                        OutOfBothLoopsPastATry(pass);
                        OutOfATryInsideACatch([3, pass, 5], 2);
                    }
                    return _log;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });
}

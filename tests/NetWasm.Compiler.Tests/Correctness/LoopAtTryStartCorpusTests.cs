// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop with two ways out that is the first code of a try, with another protected block after it, at every preset against
// desktop: both ways out go on to that block.
public sealed class LoopAtTryStartCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void BothWaysOutOfTheLoopReachTheCodeAfterIt(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopAtTryStartCorpus" + optimization,
            "NetWasm.Correctness.LoopAtTryStart",
            """
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LoopAtTryStart;

            public static class EntryPoint
            {
                private static readonly object Gate = new();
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
                private static void TwoTestsAtTheEnd()
                {
                    try
                    {
                        do { Log(2); } while (More(3) && More(4));
                        try { Work(3); } catch (InvalidOperationException) { Log(4); }
                    }
                    catch (FormatException) { Log(5); }
                    Log(6);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void TwoBreaks()
                {
                    try
                    {
                        while (true)
                        {
                            if (!More(3)) break;
                            Log(7);
                            if (!More(4)) break;
                            Work(8);
                        }
                        lock (Gate) { Work(9); }
                    }
                    catch (InvalidOperationException) { Log(10); }
                    Log(11);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void AListThenATry(List<int> items)
                {
                    try
                    {
                        foreach (var item in items) Log(item);
                        try { Work(12); } finally { Log(13); }
                    }
                    catch (InvalidOperationException) when (More(2)) { Log(14); }
                    catch (InvalidOperationException) { Log(15); }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int InALoop(List<int> items)
                {
                    for (var pass = 0; pass < 3; pass++)
                    {
                        try
                        {
                            try
                            {
                                do { if (!More(5)) break; } while (More(3));
                                foreach (var item in items) { if (item == pass) return pass; Log(item); }
                                try { Work(16); } catch (FormatException) { Log(17); }
                            }
                            catch (InvalidOperationException) { Log(18); continue; }
                        }
                        finally { Log(19); }
                        Log(20);
                    }
                    return 9;
                }

                public static int Run(int input)
                {
                    _log = 1;
                    _steps = input;
                    for (var pass = 0; pass < 4; pass++)
                    {
                        TwoTestsAtTheEnd();
                        try { TwoBreaks(); } catch (Exception) { Log(21); }
                        try { AListThenATry([3, 4, 5]); } catch (Exception) { Log(22); }
                        Log(InALoop([7, pass]));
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

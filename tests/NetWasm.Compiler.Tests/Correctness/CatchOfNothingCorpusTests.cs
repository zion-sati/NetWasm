// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A catch whose try cannot throw never runs. The protected blocks inside it, and the ones after it, vary, at every preset
// against desktop.
public sealed class CatchOfNothingCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ACatchThatNeverRunsHoldsProtectedBlocks(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "CatchOfNothingCorpus" + optimization,
            "NetWasm.Correctness.CatchOfNothing",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.CatchOfNothing;

            public static class EntryPoint
            {
                private static int _log;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool Log(int value) { _log = _log * 7 + value; return (value & 1) != 0; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FilterInside(int value)
                {
                    var result = 1;
                    try { result = value; }
                    catch (Exception)
                    {
                        try { Log(2); }
                        catch (Exception) when (Log(value)) { Log(3); }
                    }
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FinallyInside(int value)
                {
                    var result = 1;
                    try { result = value + 1; }
                    catch (Exception)
                    {
                        try { Log(2); }
                        finally { Log(4); }
                    }
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int LoopInsideAndACatchAfter(int value)
                {
                    var result = 1;
                    try { result = value + 2; }
                    catch (InvalidOperationException)
                    {
                        while (true)
                        {
                            if (!Log(value)) return 0;
                            try { try { Log(5); } finally { Log(6); } }
                            catch (Exception) when (Log(value + 1)) { Log(3); }
                        }
                    }
                    catch (Exception) { try { Log(7); } catch (FormatException) { Log(8); } }
                    try { if (Log(value)) throw new FormatException(); }
                    catch (FormatException) when (Log(value + 2)) { result += 10; }
                    return result;
                }

                public static int Run(int input)
                {
                    _log = 1;
                    var result = 0;
                    for (var value = input; value < input + 3; value++)
                    {
                        result = result * 31 + FilterInside(value);
                        result = result * 31 + FinallyInside(value);
                        result = result * 31 + LoopInsideAndACatchAfter(value);
                    }
                    return unchecked(result * 31 + _log);
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });
}

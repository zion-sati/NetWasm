// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A condition one of whose arms is a constant, right before a protected block, at every preset against desktop: the arm's
// path must not branch into the try past the test.
public sealed class ConstantArmBeforeTryCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AConstantArmDecidesWhetherATryRuns(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ConstantArmBeforeTryCorpus" + optimization,
            "NetWasm.Correctness.ConstantArmBeforeTry",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.ConstantArmBeforeTry;

            public static class EntryPoint
            {
                private static readonly object Gate = new();
                private static int _log;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Log(int value) => _log = unchecked(_log * 7 + value);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void NullArm(int mode, string? text)
                {
                    if ((mode > 1 ? text : null) == null)
                    {
                        try { Log(1); if (mode == 1) throw new InvalidOperationException(); }
                        catch (InvalidOperationException) { Log(2); }
                    }
                    Log(3);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void NullArms(int mode)
                {
                    if ((mode > 1 ? (string?)null : (string?)null) == null)
                    {
                        try { Log(4); } finally { Log(5); }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ZeroArm(int mode, int other)
                {
                    if ((mode > 1 ? 0 : other) == 0)
                    {
                        lock (Gate) { Log(6); }
                    }
                    Log(7);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void OneArm(int mode, int other)
                {
                    if ((mode > 1 ? 1 : other) != 0)
                    {
                        try { try { Log(8); } finally { Log(9); } }
                        catch (Exception) { Log(10); }
                    }
                    else
                    {
                        try { Log(11); } finally { Log(12); }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void InALoopInATry(int mode, string? text)
                {
                    try
                    {
                        for (var pass = 0; pass < 3; pass++)
                        {
                            if ((mode > pass ? text : null) == null)
                            {
                                try { Log(13); if (pass == 2) throw new FormatException(); }
                                finally { Log(14); }
                            }
                        }
                    }
                    catch (FormatException) { Log(15); }
                }

                public static int Run(int input)
                {
                    _log = 1;
                    for (var mode = input; mode < input + 3; mode++)
                    {
                        NullArm(mode, "a");
                        NullArm(mode, null);
                        NullArms(mode);
                        ZeroArm(mode, 0);
                        ZeroArm(mode, 5);
                        OneArm(mode, 0);
                        OneArm(mode, 5);
                        InALoopInATry(mode, "b");
                    }
                    return _log;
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

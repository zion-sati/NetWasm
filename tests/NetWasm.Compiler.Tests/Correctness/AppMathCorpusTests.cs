// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A program may declare its own System.Math, and C# then binds Math.Exp to it: its functions are the program's, with
// whatever effects they have, not CoreLib's floating functions that cannot throw. Against desktop .NET 11 at every
// level, a loop whose results nothing reads, a call repeated with the same argument and a call whose argument the
// loop does not change each run the program's Exp as often as the source calls it.
public sealed class AppMathCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AProgramsOwnMathKeepsItsCalls(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "AppMathCorpus",
            "NetWasm.Correctness.AppMath",
            Source,
            [.. Enumerable.Range(0, 3)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #pragma warning disable CS0436
        using System.Runtime.CompilerServices;

        namespace System
        {
            public static class Math
            {
                public static int Calls;

                public static double Exp(double value)
                {
                    Calls++;
                    return value * 0.5;
                }
            }
        }

        namespace NetWasm.Correctness.AppMath
        {
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    System.Math.Calls = 0;
                    var result = input switch
                    {
                        0 => Unread(input + 10),
                        1 => Repeated(input + 3),
                        2 => Invariant(input + 5, input * 2.0),
                        _ => throw new System.ArgumentOutOfRangeException(nameof(input)),
                    };
                    return result * 1000 + System.Math.Calls;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Unread(int count)
                {
                    for (var i = 0; i < count; i++) _ = System.Math.Exp(i);
                    return 3;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Repeated(int value) => (int)(System.Math.Exp(value) + System.Math.Exp(value));

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Invariant(int count, double value)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++) sum += System.Math.Exp(value);
                    return (int)sum;
                }

                public static int Trace() => 0;
            }
        }
        """;
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Math.Clamp of floating values throws ArgumentException when min > max, so a loop that
// calls it with arguments the loop never changes throws only once it reaches the call:
// never when the loop runs no iteration, and only after what the loop did before the
// call. A loop with no iteration, one that writes a static field first, an empty array
// in an elementwise loop and an expression of the call in a loop with no iteration each
// match desktop, and so do the same loops with iterations.
public sealed class ThrowingMathCallCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ThrowingMathCallsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ThrowingMathCallCorpus",
            "NetWasm.Correctness.ThrowingMathCall",
            Source,
            [.. Enumerable.Range(0, 10)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.ThrowingMathCall;

            public static class EntryPoint
            {
                private static int s_count;

                public static int Run(int input)
                {
                    s_count = 0;
                    // Even inputs pass min > max, odd ones min < max.
                    var low = input % 2 == 0 ? 2.0 : -1.0;
                    var high = input % 2 == 0 ? 1.0 : 1.0;
                    try
                    {
                        var value = (input / 2) switch
                        {
                            0 => NoIteration(0, 0.5, low, high),
                            1 => CountedFirst(3, 0.5, low, high),
                            2 => Elementwise(Array.Empty<double>(), low, high),
                            3 => Expression(0, 0.5, low, high),
                            4 => Elementwise(new double[] { 0.25, 3 }, low, high) + Expression(2, 0.5, low, high),
                            _ => throw new InvalidOperationException(),
                        };
                        return (int)Math.Round(value * 1000) * 100 + s_count;
                    }
                    catch (ArgumentException)
                    {
                        return -1000 - s_count;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double NoIteration(int count, double value, double low, double high)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++) sum += Math.Clamp(value, low, high);
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double CountedFirst(int count, double value, double low, double high)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        s_count++;
                        sum += Math.Clamp(value, low, high);
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double Elementwise(double[] values, double low, double high)
                {
                    var result = new double[values.Length];
                    for (var i = 0; i < values.Length; i++) result[i] = values[i] * Math.Clamp(0.5, low, high);
                    var sum = 0.0;
                    foreach (var item in result) sum += item;
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double Expression(int count, double value, double low, double high)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++) sum += i * (Math.Clamp(value, low, high) * 2 + 1);
                    return sum;
                }

                public static int Trace() => 0;
            }
            """;
}

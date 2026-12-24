// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Pure Math and MathF calls of values a loop does not change, moved ahead of it: nested in each other, in a sum, of a
// single-precision value, around a value the loop changes (only the inner call moves), and in a loop that runs no
// iteration, calls side by side, and a call of an outer loop's value and a moved call in an inner loop. Every result
// matches desktop to six decimals.
public sealed class LoopInvariantCallCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void LoopInvariantCallsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopInvariantCallCorpus",
            "NetWasm.Correctness.LoopInvariantCall",
            Source,
            [.. Enumerable.Range(0, 7)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.LoopInvariantCall;

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var hash = 17L;
                    for (var i = 0; i <= 12; i++)
                    {
                        var x = i * 0.37 + 0.5;
                        var value = input switch
                        {
                            0 => Nested(x, i),
                            1 => Sum(x, i),
                            2 => Single((float)x, i),
                            3 => AroundChanged(x, i),
                            4 => Divided(x, i),
                            5 => Apart(x, i),
                            6 => InnerOfOuter(x, i),
                            _ => throw new ArgumentOutOfRangeException(nameof(input)),
                        };
                        // Six decimals: a value computed from the wrong inputs is far off, while the libraries' last
                        // bits may differ.
                        hash = unchecked(hash * 31 + (long)Math.Round(value * 1e6));
                    }
                    return (int)(hash ^ (hash >> 32));
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double Nested(double x, int count)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        sum += Math.Sqrt(Math.Abs(Math.Sin(x))) * i;
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double Sum(double x, int count)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        sum += Math.Exp(Math.Sin(x) + Math.Cos(x)) - i;
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double Single(float x, int count)
                {
                    var sum = 0f;
                    for (var i = 0; i < count; i++)
                    {
                        sum += MathF.Sqrt(MathF.Abs(MathF.Cos(x))) + i;
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double AroundChanged(double x, int count)
                {
                    var y = 0.25;
                    for (var i = 0; i < count; i++)
                    {
                        y = Math.Sqrt(Math.Abs(Math.Sin(x)) + y);
                    }
                    return y;
                }

                // The outer loop moves the root; the inner loop moves the power of its own outer value.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double InnerOfOuter(double x, int count)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        for (var j = 0; j < 3; j++)
                        {
                            sum += Math.Pow(i + 0.5, Math.Sqrt(x)) * j;
                        }
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double Apart(double x, int count)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        sum += Math.Sin(x) * i + Math.Sqrt(Math.Cos(x) + 2);
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static double Divided(double x, int count)
                {
                    var sum = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        sum += Math.Sqrt(x / Math.Sqrt(x + 1)) * (i + 1);
                    }
                    return sum;
                }

                public static int Trace() => 0;
            }
            """;
}

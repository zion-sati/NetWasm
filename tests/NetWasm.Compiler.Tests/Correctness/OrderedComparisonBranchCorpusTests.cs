// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Branches on floating-point ordering comparisons whose arms the structurers place by where the comparison holds:
// regula falsi's loop, whose goto chain continues where |fw| > ftol holds and leaves where it fails; a guard that
// returns where a > b holds (Roslyn's ble.un); a > b, >= and < chains on floats and doubles mixed with int conditions;
// and the && of three < comparisons, whose arms only branch. NaN, infinities and both zeros reach every comparison,
// where an arm placed by the wrong outcome would differ; every level returns desktop's values.
public sealed class OrderedComparisonBranchCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void OrderedComparisonBranchesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "OrderedComparisonBranchCorpus",
            "NetWasm.Correctness.OrderedComparisonBranch",
            Source,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 23, 31, -1, -9, 100, 255, int.MinValue, int.MaxValue])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.OrderedComparisonBranch;

        public static class EntryPoint
        {
            private static readonly double[] Values =
            [
                double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0.0, -0.0, 1.0, -1.0, 0.5,
                1e-12, -1e-12, 2.5, -2.5, 1e300, double.Epsilon, 0.25, 3.0,
            ];

            private static double Value(int input) => Values[input & 15];

            private static double FG(double x) => -1.0 - (x * (1.0 - (x * x)));

            // Regula falsi, as the Benchstone reads it: each pass leaves where the interval is small enough or where
            // |fw| > ftol fails, NaN included, and continues where it holds.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Regula(double a, double b, double xtol, double ftol, int ntol)
            {
                int iflag = 0;
                double fa = FG(a), fb = FG(b), signfa = fa < 0.0 ? -1.0 : 1.0, w = a, fw = fa, prevfw;
                for (int i = 1; i <= ntol; i++)
                {
                    if (Math.Abs(b - a) / 2.0 <= xtol)
                    {
                        goto L99;
                    }
                    if (Math.Abs(fw) > ftol)
                    {
                        goto L9;
                    }
                    a = w;
                    b = w;
                    iflag = 1;
                    goto L99;
                L9:
                    w = (fa * b - fb * a) / (fa - fb);
                    prevfw = fw < 0.0 ? -1.0 : 1.0;
                    fw = FG(w);
                    if (signfa * fw < 0.0)
                    {
                        b = w;
                        fb = fw;
                        if (fw * prevfw > 0.0)
                        {
                            fa /= 2.0;
                        }
                    }
                    else
                    {
                        a = w;
                        fa = fw;
                        if (fw * prevfw > 0.0)
                        {
                            fb /= 2.0;
                        }
                    }
                    iflag += i;
                }
            L99:
                return iflag * 31 + (int)(BitConverter.DoubleToInt64Bits(a) ^ BitConverter.DoubleToInt64Bits(b) >> 7);
            }

            // A guard that returns where a > b holds: Roslyn branches past it with ble.un.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Guard(double a, double b, int count)
            {
                var total = 0;
                for (var i = 0; i < count; i++)
                {
                    if (a > b)
                    {
                        total = total * 3 + i;
                        return total;
                    }
                    a += 1.0;
                    total += 7;
                }
                return total;
            }

            // An else-if chain of int and ordering conditions, on doubles and on floats, each arm with code.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Chain(int selector, double x, float y)
            {
                int result;
                if (selector == 3)
                {
                    result = 11;
                }
                else if (x > 0.5)
                {
                    result = 13;
                }
                else if (!(x >= -1.0))
                {
                    result = 17;
                }
                else if (y < 2.5f)
                {
                    result = 19;
                }
                else if (!(y <= 0.25f))
                {
                    result = 23;
                }
                else
                {
                    result = 29;
                }
                return result * 37 + selector;
            }

            // Goto chain on floats: continue where each comparison holds, leave with a code arm where it fails.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Steps(float start, float limit)
            {
                var steps = 0;
                var x = start;
                while (steps < 40)
                {
                    if (x < limit)
                    {
                        goto Next;
                    }
                    steps += 100;
                    break;
                Next:
                    if (x >= -limit)
                    {
                        goto Step;
                    }
                    steps += 1000;
                    break;
                Step:
                    x = x * 1.5f + 0.25f;
                    steps++;
                }
                return steps;
            }

            // The && of three < comparisons, which only branch where each fails.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int All(double a, double b, double c) =>
                Math.Abs(a) < 0.000001 && Math.Abs(b) < 0.000001 && Math.Abs(c) < 0.000001 ? 1 : 0;

            public static int Run(int input)
            {
                var x = Value(input);
                var y = Value(input >> 4);
                var hash = Regula(1.0, 2.0, 0.0000001, 0.0000000001, 30);
                hash = hash * 31 + Regula(x, 2.0, 0.0000001, y, 30);
                hash = hash * 31 + Regula(1.0, x, y, 0.0000000001, 30);
                hash = hash * 31 + Guard(x, y, 5);
                hash = hash * 31 + Chain(input & 7, x, (float)y);
                hash = hash * 31 + Steps((float)x, (float)y);
                hash = hash * 31 + All(x, y, x * y);
                return hash;
            }

            public static int RunDesktop(int input) => Run(input);

            public static int Trace() => 0;
        }
        """;
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Tests of floating locals that hold constants, against desktop .NET 11 at every level: a debug flag that is 0 (as
// BenchF's NewtE has), -0.0 against +0.0, NaN under every ordered and unordered comparison, a float32 constant
// compared with a float64 one, and a local two paths store zeroes of different signs to.
public sealed class FloatConstantBranchCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FloatConstantBranchesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "FloatConstantBranchCorpus",
            "NetWasm.Correctness.FloatConstantBranches",
            Source,
            [.. Enumerable.Range(0, 8)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.FloatConstantBranches;

        public static class Counter
        {
            public static int Value;
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => DebugFlag(10),
                1 => SignedZero(),
                2 => NotANumber(),
                3 => SingleNotANumber(),
                4 => Narrow(),
                5 => Joined(input),
                6 => Joined(input - 3),
                7 => DebugInLoop(20),
                _ => -1,
            };

            public static int Trace() => 0;

            private static int DebugFlag(int value)
            {
                double debug = 0;
                if (debug != 0) value += Noisy();
                if (debug == 0) value += 1;
                return value * 100 + Counter.Value;
            }

            private static int SignedZero()
            {
                double zero = -0.0;
                var result = 0;
                if (zero == 0.0) result |= 1;
                if (zero < 0.0) result |= 2;
                if (1 / zero < 0) result |= 4;
                return result;
            }

            private static int NotANumber()
            {
                double nan = double.NaN;
                double other = double.NaN;
                var result = 0;
                if (nan != other) result |= 1;
                if (nan == other) result |= 2;
                if (nan < 1) result |= 4;
                if (!(nan >= 1)) result |= 8;
                if (nan > 1) result |= 16;
                if (!(nan <= 1)) result |= 32;
                if (!(nan < 1)) result |= 64;
                if (!(nan > 1)) result |= 128;
                return result;
            }

            private static int SingleNotANumber()
            {
                float nan = float.NaN;
                float one = 1;
                var result = 0;
                if (nan > one) result |= 1;
                if (!(nan <= one)) result |= 2;
                if (nan != one) result |= 4;
                if (one >= nan) result |= 8;
                return result;
            }

            private static int Narrow()
            {
                float tenth = 0.1f;
                float half = 1.5f;
                var result = 0;
                if (tenth == 0.1) result |= 1;
                if (tenth == 0.1f) result |= 2;
                if (half == 1.5) result |= 4;
                return result;
            }

            private static int Joined(int input)
            {
                double zero = input > 3 ? -0.0 : 0.0;
                return 1 / zero < 0 ? 1 : 2;
            }

            private static int DebugInLoop(int count)
            {
                double debug = 0;
                double sum = 0;
                for (var index = 0; index < count; index++)
                {
                    sum += index * 0.5;
                    if (debug != 0) Counter.Value += Noisy();
                }
                return (int)sum + Counter.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Noisy() => ++Counter.Value;
        }
        """;
}

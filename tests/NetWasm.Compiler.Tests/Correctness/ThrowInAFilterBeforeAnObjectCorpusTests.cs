// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A check that an exception filter calls comes into it, with its throw, in a method that also makes an object it does not
// keep: the method's blocks are put in order again, and the filter still ends where a filter has to.
public sealed class ThrowInAFilterBeforeAnObjectCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.O0, InProcess)]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm64-Direct-Linked")]
    public void TheHandlerRunsAsOnDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("ThrowInAFilterBeforeAnObject", "NetWasm.Correctness.ThrowInAFilterBeforeAnObject",
            Source, [.. Enumerable.Range(0, 40)])
        {
            Optimization = optimization,
            ReportAllMismatches = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ThrowInAFilterBeforeAnObject;

        public sealed class Holder(int value)
        {
            public int Value = value;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var value = input / 5;
                try
                {
                    return (input % 5) switch
                    {
                        0 => ADate(value),
                        1 => ACheck(value),
                        2 => AlwaysThrows(value),
                        3 => TwoFilters(value),
                        _ => InALoop(value),
                    };
                }
                catch (InvalidOperationException exception)
                {
                    return -exception.Message.Length;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fail(int value)
            {
                if (value != 7) throw new InvalidOperationException(new string('x', value + 1));
            }

            private static int Checked(int value) =>
                value == 3 ? throw new ArgumentOutOfRangeException(nameof(value)) : value * 2;

            private static bool Never(int value) => throw new ArgumentException(nameof(value));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ADate(int value)
            {
                var result = 1;
                try { Fail(value); }
                catch (Exception) when (new DateTime(2000, value, 2).Ticks > 5) { result += value; }
                var made = new Holder(result);
                return made.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ACheck(int value)
            {
                var result = 1;
                try { Fail(value); }
                catch (InvalidOperationException exception) when (Checked(value) + exception.Message.Length > 4) { result += value; }
                var made = new Holder(result);
                return made.Value * 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AlwaysThrows(int value)
            {
                var result = 1;
                try { Fail(value); }
                catch (InvalidOperationException) when (Never(value)) { result += value; }
                var made = new Holder(result);
                return made.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoFilters(int value)
            {
                var result = 1;
                try { Fail(value); }
                catch (InvalidOperationException) when (Checked(value) > 8) { result += value; }
                catch (Exception exception) when (Checked(value + 1) > exception.Message.Length + 1) { result -= value; }
                finally { result *= 3; }
                var made = new Holder(result);
                return made.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InALoop(int value)
            {
                var result = 1;
                for (var round = 0; round < 9; round++)
                {
                    try
                    {
                        for (var step = 0; step < value; step++) Fail(step + round);
                    }
                    catch (InvalidOperationException) when (Checked(round == 3 ? 4 : round) >= 0) { result = result * 3 + round; }
                    var made = new Holder(result);
                    result = made.Value + 1;
                }
                return result;
            }
        }
        """;
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A reference that may be null is tested for it as the first thing in a protected block, in a method that also makes an object
// it does not keep: the path that brings null enters the block at its start, as every path does.
public sealed class NullBeforeATryCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.O0, InProcess)]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm64-Direct-Linked")]
    public void TheTestRunsAsOnDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("NullBeforeATry", "NetWasm.Correctness.NullBeforeATry",
            Source, [.. Enumerable.Range(0, 48)])
        {
            Optimization = optimization,
            ReportAllMismatches = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.NullBeforeATry;

        public sealed class Holder(int value)
        {
            public int Value = value;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var value = input / 4;
                return (input % 4) switch
                {
                    0 => WithACatch(value),
                    1 => WithAFinally(value),
                    2 => Nested(value),
                    _ => InALoop(value),
                };
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Holder Make(int value) => new(value + 5);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Use(int value) => value % 5 == 4 ? throw new InvalidOperationException() : value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WithACatch(int value)
            {
                var result = 1;
                var held = (value & 1) == 0 ? Make(value) : null;
                try { result += Use(held?.Value ?? value); }
                catch (InvalidOperationException) { result = -value; }
                var made = new Holder(result);
                return made.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WithAFinally(int value)
            {
                var result = 1;
                try
                {
                    var held = (value & 1) == 0 ? Make(value) : null;
                    try { if (held != null) result += Use(held.Value); else result *= 7; }
                    finally { result = result * 3 + 1; }
                }
                catch (InvalidOperationException) { result += 100; }
                var made = new Holder(result);
                return made.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int value)
            {
                var result = 1;
                var held = (value & 1) == 0 ? Make(value) : null;
                try
                {
                    try { result += Use(held?.Value ?? value); }
                    catch (InvalidOperationException) when (value > 6) { result = value * 2; }
                }
                catch (InvalidOperationException) { result = value * 3; }
                var made = new Holder(result);
                return made.Value * 2;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InALoop(int value)
            {
                var result = 1;
                for (var round = 0; round < 6; round++)
                {
                    var held = ((value + round) & 1) == 0 ? Make(value) : null;
                    try { result = result * 3 + Use(held?.Value ?? round); }
                    catch (InvalidOperationException) { result -= round; continue; }
                    var made = new Holder(result);
                    result = made.Value + 1;
                }
                return result;
            }
        }
        """;
}

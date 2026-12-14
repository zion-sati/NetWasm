// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A loop in an if's arm whose break leaves for the if's join, while its condition's exit goes elsewhere (a throw, here),
// has no label to reach the join by: ending the loop body's sequence there continued the loop. Structuring failed the
// edge check with NW1011 at every level, so such a method did not compile. The break now branches to a label ending the
// arm, which falls out to the join.
public sealed class LoopExitToEnclosingJoinCompilationTests
{
    private const string Source = """
        using System;

        public static class Walks
        {
            public static void Fail() => throw new InvalidOperationException();

            // Each arm of the if walks with a loop whose condition's exit throws and whose normal end, a break, leaves for the
            // if's join: the code after the if.
            public static int Arms(int change, int[] xs, int[] ys)
            {
                var seen = 0;
                try
                {
                    if (change < 4)
                    {
                        var index = 0;
                        while (true)
                        {
                            if (xs.Length + change == 33) Fail();
                            var found = false;
                            while ((uint)index < (uint)xs.Length)
                            {
                                if (xs[index++] >= -1) { found = true; break; }
                            }
                            if (!found) break;
                            seen += 1;
                        }
                    }
                    else
                    {
                        var index = 0;
                        while (true)
                        {
                            if (ys.Length == change + 25) Fail();
                            var found = false;
                            while ((uint)index < (uint)ys.Length)
                            {
                                if (ys[index++] >= 0) { found = true; break; }
                            }
                            if (!found) break;
                            seen += 2;
                        }
                    }
                    return -seen;
                }
                catch (InvalidOperationException)
                {
                    return 1000 + seen;
                }
            }

            // The same shape with a finally and a nested if around the loop.
            public static int Nested(int change, int[] xs)
            {
                var seen = 0;
                var cleaned = 0;
                try
                {
                    if (change % 2 == 0)
                    {
                        if (change > 2)
                        {
                            var index = 0;
                            while (true)
                            {
                                if (xs.Length < change) Fail();
                                var found = false;
                                while (index < xs.Length)
                                {
                                    if (xs[index++] % 3 == 0) { found = true; break; }
                                }
                                if (!found) break;
                                seen += xs[index - 1];
                            }
                        }
                        else
                        {
                            seen = -5;
                        }
                    }
                    else
                    {
                        var index = xs.Length;
                        while (true)
                        {
                            if (index > xs.Length) Fail();
                            var found = false;
                            while (index > 0)
                            {
                                if (xs[--index] % 2 == 1) { found = true; break; }
                            }
                            if (!found) break;
                            seen += 3;
                        }
                    }
                    seen *= 7;
                }
                catch (InvalidOperationException)
                {
                    seen += 10000;
                }
                finally
                {
                    cleaned = 1;
                }
                return seen * 10 + cleaned;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var xs = new int[30];
                var ys = new int[31 + input % 3];
                for (var index = 0; index < xs.Length; index += 2)
                {
                    xs[index] = index - 3;
                }
                for (var index = 0; index < ys.Length; index += 3)
                {
                    ys[index] = -index;
                }
                return input < 10 ? Walks.Arms(input, xs, ys) : Walks.Nested(input - 10, xs);
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void ALoopThatBreaksToItsArmsJoinCompilesAndRunsAsOnDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopExitToEnclosingJoin", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        // As desktop .NET computes them: each arm's walk to its end, each arm's throw, the nested arms with a finally,
        // and their throw.
        foreach (var (input, expected) in new[]
        {
            (0, -29), (3, 1000), (4, -44), (5, -46), (6, 1000), (7, 1000),
            (10, -349), (11, 2731), (12, -349), (13, 2731), (14, 3151), (50, 100001),
        })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A loop that calls a function at one call of the program, copied behind a test of what it never changes, makes that one
// call from the copy, from the loop as written and, at O3, from the method's twin. Binaryen inlines a function into its
// one caller; the copies of one call are given its hint, so Binaryen inlines the function at each as it would at the one
// call, through the real wasm-opt. The expected results are desktop .NET 11's.
public sealed class CopiedCallInliningCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class CostMatrix
        {
            private readonly float[][] _costs;

            public CostMatrix(double[] values)
            {
                _costs = new float[values.Length - 1][];
                for (var i = 0; i < values.Length - 1; i++)
                {
                    _costs[i] = new float[values.Length - i - 1];
                    var sum = values[i];
                    var squares = sum * sum;
                    for (var j = i + 1; j < values.Length; j++)
                    {
                        sum += values[j];
                        squares += values[j] * values[j];
                        var size = j - i + 1;
                        var mean = sum / size;
                        _costs[i][j - i - 1] = (float)((squares / size - mean * mean) * size);
                    }
                }
            }

            // The cost of the segment that starts after from and ends at to. The checks keep it too long for the compiler to
            // inline it itself.
            public double CostBetween(int from, int to)
            {
                if (from < 0)
                    throw new ArgumentOutOfRangeException(nameof(from));
                if (to < from || to > _costs.Length)
                    throw new ArgumentOutOfRangeException(nameof(to));
                if (from >= _costs.Length || from == to)
                    return 0;
                return _costs[from][to - from - 1];
            }
        }

        public static class EntryPoint
        {
            // The innermost loop calls costs.CostBetween at one call of the program, on arguments it never changes: the
            // optimizer copies the loop behind a test of them, so that one call is made from the copy, from the loop as written
            // and, at O3, from the method's twin.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Segment(float[][] cost, int[][] previous, double[] values, CostMatrix costs, int segments)
            {
                for (var start = 0; start < values.Length; start++)
                {
                    var row = cost[start];
                    for (var k = 0; k < segments; k++)
                    {
                        if (previous[start][k] < 0)
                            continue;
                        for (var end = start + 1; end < values.Length; end++)
                        {
                            var total = row[k] + costs.CostBetween(start, end);
                            if (previous[end][k + 1] < 0 || total < cost[end][k + 1])
                            {
                                cost[end][k + 1] = (float)total;
                                previous[end][k + 1] = start;
                            }
                        }
                    }
                }
            }

            public static int Run(int input)
            {
                var count = 24 + (input & 15);
                var values = new double[count];
                var seed = input;
                for (var i = 0; i < count; i++)
                {
                    seed = seed * 1103515245 + 12345;
                    values[i] = ((seed >> 16) & 1023) / 8.0;
                }
                var segments = 3 + (input & 3);
                var cost = new float[count][];
                var previous = new int[count][];
                for (var i = 0; i < count; i++)
                {
                    cost[i] = new float[segments + 1];
                    previous[i] = new int[segments + 1];
                    Array.Fill(previous[i], -1);
                }
                previous[0][0] = 0;
                Segment(cost, previous, values, new CostMatrix(values), segments);
                var hash = 17;
                for (var i = 0; i < count; i++)
                {
                    for (var k = 0; k <= segments; k++)
                        hash = hash * 31 + previous[i][k] * 7 + (int)(cost[i][k] * 16);
                }
                return hash;
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Builds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm32, FinalWasmOptimization.O0 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O0 },
    };

    // Desktop .NET 11.0.0's results.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 1466970556), (1, -206986432), (2, 1515070259), (3, 457856577), (5, -620556698), (77, 779501262),
            (255, -1480862344), (-3, 1588571674), (40000, 148856554)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void ACopiedCallIsInlinedAtEachCopyAsAtTheOneCall(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"CopiedCallInlining_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
        if (preset == FinalWasmOptimization.O0) return;
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var wasmTools = services.GetRequiredService<IWasmTools>();
        var compiled = Path.Combine(assets.Directory, "compiled.wasm");
        var optimized = Path.Combine(assets.Directory, "optimized.wasm");
        File.WriteAllBytes(compiled, result.ApplicationModule);
        // The copies make the one call more than once.
        Assert.True(Calls().Count(Print(compiled)) > 1);

        services.GetRequiredService<IComponentCoreModuleOptimizer>().Optimize(compiled, optimized,
            target == WasmTarget.Wasm64 ? ComponentTarget.Wasm64Wasi03 : ComponentTarget.Wasm32Wasi03, preset, keepNames: true);

        // Binaryen inlined CostBetween at each of them, and nothing calls it.
        var printed = Print(optimized);
        Assert.Equal(0, Calls().Count(printed));
        Assert.DoesNotContain("(func $CostMatrix::CostBetween", printed, StringComparison.Ordinal);
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(File.ReadAllBytes(optimized), assets.Directory, input, target, result.StaticDataEnd));
        }

        string Print(string module)
        {
            var text = wasmTools.Run("print", module);
            Assert.True(text.ExitCode == 0, text.StandardError);
            return text.StandardOutput;
        }
    }

    private static Regex Calls() => new(@"call \$CostMatrix::CostBetween\b");
}

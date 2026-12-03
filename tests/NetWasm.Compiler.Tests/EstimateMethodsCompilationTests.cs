// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Upstream writes the scalar estimate methods as [Intrinsic] calls of themselves, which a runtime that has no such
// intrinsic runs as unbounded recursion; NetWasm takes their software form, as Mono does: double and float
// MultiplyAddEstimate, and Math and MathF ReciprocalEstimate and ReciprocalSqrtEstimate return what that form computes
// at every level.
public sealed class EstimateMethodsCompilationTests
{
    private const string Source = """
        using System;

        namespace Estimates;

        public static class EntryPoint
        {
            public static int Run(int seed)
            {
                var x = seed + 0.5;
                var f = seed + 0.25f;
                var score = 0;
                if (double.MultiplyAddEstimate(x, 4.0, -1.0) == x * 4.0 - 1.0) score |= 1;
                if (float.MultiplyAddEstimate(f, 2f, 3f) == f * 2f + 3f) score |= 2;
                if (Math.ReciprocalEstimate(x) == 1.0 / x) score |= 4;
                if (Math.ReciprocalSqrtEstimate(x * x) == 1.0 / Math.Sqrt(x * x)) score |= 8;
                if (MathF.ReciprocalEstimate(f) == 1f / f) score |= 16;
                if (MathF.ReciprocalSqrtEstimate(f * f) == 1f / MathF.Sqrt(f * f)) score |= 32;
                return score;
            }
        }
        """;

    public static TheoryData<FinalWasmOptimization, WasmTarget> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, WasmTarget>();
        foreach (var level in new[] { FinalWasmOptimization.None, FinalWasmOptimization.O0, FinalWasmOptimization.O3, FinalWasmOptimization.Oz })
        {
            cases.Add(level, WasmTarget.Wasm32);
        }
        cases.Add(FinalWasmOptimization.O3, WasmTarget.Wasm64);
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EachEstimateReturnsItsSoftwareForm(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Estimates", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "Estimates.EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(63, CompilerTestSupport.ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 3, target, result.StaticDataEnd));
    }
}

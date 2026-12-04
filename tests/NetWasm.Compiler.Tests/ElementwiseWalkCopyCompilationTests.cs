// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A span walk that folds its elements and copies each one to a local the code after the loop reads: the vectorized
// walk leaves the local holding the last element, whether the vector loop or its scalar tail read it, at every length
// around the vector width (the vector loop reads the copy once, after it ends, not on each iteration).
public sealed class ElementwiseWalkCopyCompilationTests
{
    private const string Source = """
        using System;

        namespace WalkCopy;

        public static class EntryPoint
        {
            static int Fold(ReadOnlySpan<int> values)
            {
                var last = -1;
                var sum = 0;
                foreach (var value in values)
                {
                    last = value;
                    sum += value | 1;
                }
                return unchecked(sum * 31 + last);
            }

            // Every length from 0 to 13, each over its own values, folded into one result.
            public static int Run(int seed)
            {
                var folded = 17;
                var data = new int[13];
                for (var length = 0; length <= 13; length++)
                {
                    for (var i = 0; i < length; i++) data[i] = unchecked(seed * (i + 3) + length * 7 - i * i);
                    folded = unchecked(folded * 131 + Fold(data.AsSpan(0, length)));
                }
                return folded;
            }
        }
        """;

    public static TheoryData<FinalWasmOptimization, WasmTarget, bool> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, WasmTarget, bool>();
        foreach (var level in new[] { FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz })
        {
            cases.Add(level, WasmTarget.Wasm32, true);
            cases.Add(level, WasmTarget.Wasm32, false);
        }
        cases.Add(FinalWasmOptimization.O3, WasmTarget.Wasm64, true);
        cases.Add(FinalWasmOptimization.Oz, WasmTarget.Wasm64, true);
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheCopyHoldsTheLastElementAtEveryLength(FinalWasmOptimization optimization, WasmTarget target, bool optimizedIl)
    {
        using var assets = TestAssets.Create();
        var assembly = optimizedIl
            ? assets.CompileOptimizedSource("WalkCopy", Source)
            : assets.CompileSource("WalkCopy", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "WalkCopy.EntryPoint", "Run", [], Target: target, Optimization: optimization));

        foreach (var seed in new[] { 5, -9 })
        {
            Assert.Equal(Expected(seed), CompilerTestSupport.ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, seed, target, result.StaticDataEnd));
        }
    }

    // The same computation in the test.
    private static int Expected(int seed)
    {
        var folded = 17;
        var data = new int[13];
        for (var length = 0; length <= 13; length++)
        {
            for (var i = 0; i < length; i++) data[i] = unchecked(seed * (i + 3) + length * 7 - i * i);
            var last = -1;
            var sum = 0;
            foreach (var value in data.AsSpan(0, length))
            {
                last = value;
                sum += value | 1;
            }
            folded = unchecked(folded * 131 + unchecked(sum * 31 + last));
        }
        return folded;
    }
}

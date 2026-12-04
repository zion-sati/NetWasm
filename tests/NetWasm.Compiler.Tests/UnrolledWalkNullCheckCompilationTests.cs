// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A walk `do { sum += p | 1; p = ref Unsafe.Add(ref p, 1); n--; } while (n != 0)` that the walk unroller runs four
// elements at a time reads its elements unchecked only where none of them is at address 0: over an array it sums
// every length as O0 does, and from a null reference it throws NullReferenceException at its first element, as O0
// does, at every level.
public sealed class UnrolledWalkNullCheckCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace UnrolledWalk;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Walk(ref short start, uint length)
            {
                var result = 0;
                var count = length;
                if (count > 0)
                {
                    ref short p = ref start;
                    do
                    {
                        result += p | 1;
                        p = ref Unsafe.Add(ref p, 1);
                        count--;
                    } while (count != 0);
                }
                return result;
            }

            // Every length from 0 to 11 over an array, folded, then a walk of 6 from a null reference.
            public static int Run(int seed)
            {
                var folded = 17;
                var data = new short[11];
                for (var i = 0; i < data.Length; i++) data[i] = unchecked((short)(seed * (i + 5) - i * 977));
                for (var length = 0; length <= 11; length++)
                {
                    var sum = length == 0 ? Walk(ref Unsafe.NullRef<short>(), 0) : Walk(ref data[0], (uint)length);
                    folded = unchecked(folded * 131 + sum);
                }
                try
                {
                    Walk(ref Unsafe.NullRef<short>(), 6);
                    return -1;
                }
                catch (NullReferenceException)
                {
                    return folded & 0x3fffffff;
                }
            }
        }
        """;

    public static TheoryData<FinalWasmOptimization, WasmTarget> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, WasmTarget>();
        foreach (var level in new[]
                 {
                     FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.O3,
                     FinalWasmOptimization.Os, FinalWasmOptimization.Oz,
                 })
        {
            cases.Add(level, WasmTarget.Wasm32);
        }
        cases.Add(FinalWasmOptimization.O3, WasmTarget.Wasm64);
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheWalkSumsAsO0DoesAndThrowsFromNull(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("UnrolledWalk", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "UnrolledWalk.EntryPoint", "Run", [], Target: target, Optimization: optimization));

        foreach (var seed in new[] { 3, -11 })
        {
            Assert.Equal(Expected(seed), CompilerTestSupport.ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, seed, target, result.StaticDataEnd));
        }
    }

    // The array sums as the test computes them.
    private static int Expected(int seed)
    {
        var folded = 17;
        var data = new short[11];
        for (var i = 0; i < data.Length; i++) data[i] = unchecked((short)(seed * (i + 5) - i * 977));
        for (var length = 0; length <= 11; length++)
        {
            var sum = 0;
            for (var i = 0; i < length; i++) sum += data[i] | 1;
            folded = unchecked(folded * 131 + sum);
        }
        return folded & 0x3fffffff;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A rectangular array element's address is never 0 (the address checks its array and indices), so the reads an
// inlined method makes through `ref a[l, 1]` arguments need no null checks of their own. The midpoint of three such
// elements over every row computes as O0 does at every level, and a null array still throws NullReferenceException
// where the address is taken.
public sealed class RectangularElementAddressNullCheckCompilationTests
{
    private const string Source = """
        using System;

        namespace RectangularAddresses;

        public static class EntryPoint
        {
            static int Middle(ref int x, ref int y, ref int z)
            {
                if (x < y)
                {
                    if (y < z) return y;
                    return x < z ? z : x;
                }
                if (x < z) return x;
                return y < z ? z : y;
            }

            static int Fold(int[,] a, int rows)
            {
                var folded = 17;
                for (var l = 1; l <= rows; l++) folded = unchecked(folded * 131 + Middle(ref a[l, 1], ref a[l, 2], ref a[l, 3]));
                return folded;
            }

            // The midpoints of 40 rows, folded, then the same over a null array.
            public static int Run(int seed)
            {
                var a = new int[41, 4];
                var j = seed;
                for (var i = 1; i <= 40; i++)
                {
                    a[i, 1] = j & 32767;
                    a[i, 2] = (j + 11111) & 32767;
                    a[i, 3] = (j + 22222) & 32767;
                    j = unchecked(j + 33333);
                }
                var folded = Fold(a, 40);
                try
                {
                    Fold(null!, 1);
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
    public void TheMidpointsComputeAsO0DoAndANullArrayThrows(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("RectangularAddresses", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "RectangularAddresses.EntryPoint", "Run", [], Target: target, Optimization: optimization));

        foreach (var seed in new[] { 99999, -7 })
        {
            Assert.Equal(Expected(seed), CompilerTestSupport.ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, seed, target, result.StaticDataEnd));
        }
    }

    private static int Expected(int seed)
    {
        var folded = 17;
        var j = seed;
        for (var i = 1; i <= 40; i++)
        {
            int x = j & 32767, y = (j + 11111) & 32767, z = (j + 22222) & 32767;
            j = unchecked(j + 33333);
            var middle = x < y ? (y < z ? y : x < z ? z : x) : (x < z ? x : y < z ? z : y);
            folded = unchecked(folded * 131 + middle);
        }
        return folded & 0x3fffffff;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A walk that moves a reference on by two elements each time a separate counter counts down, reading the element
// there and the one after it, as Perf_VectorConvert's helpers do: the versioned copy reads unchecked only where no
// element of the run is at address 0, so over an array it computes what O0 does for every count (a negative one runs
// no iteration), and from a null reference it throws NullReferenceException at its first read, at every level.
public sealed class CountedPointerWalkCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace CountedWalk;

        public struct Pair
        {
            public long A;
            public int B;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            static long Walk(ref Pair start, int count)
            {
                long accumulated = 0;
                ref Pair p = ref start;
                for (int i = count; i >= 0; --i)
                {
                    Pair first = p;
                    Pair second = Unsafe.Add(ref p, 1);
                    accumulated = accumulated * 31 + first.A - second.B;
                    p = ref Unsafe.Add(ref p, 2);
                }
                return accumulated;
            }

            // Every count from -1 to 9 over an array, folded, then a walk of three from a null reference.
            public static int Run(int seed)
            {
                var data = new Pair[20];
                for (var i = 0; i < data.Length; i++) data[i] = new Pair { A = seed * (i + 3) - i * i, B = seed - i * 7 };
                long folded = 17;
                for (var count = -1; count <= 9; count++) folded = unchecked(folded * 131 + Walk(ref data[0], count));
                try
                {
                    Walk(ref Unsafe.NullRef<Pair>(), 2);
                    return -1;
                }
                catch (NullReferenceException)
                {
                    return (int)(folded & 0x3fffffff);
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
    public void TheWalkComputesAsO0DoesAndThrowsFromNull(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("CountedWalk", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "CountedWalk.EntryPoint", "Run", [], Target: target, Optimization: optimization));

        foreach (var seed in new[] { 7, -4 })
        {
            Assert.Equal(Expected(seed), CompilerTestSupport.ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, seed, target, result.StaticDataEnd));
        }
    }

    // The array walks as the test computes them.
    private static int Expected(int seed)
    {
        var a = new long[20];
        var b = new int[20];
        for (var i = 0; i < 20; i++)
        {
            a[i] = seed * (i + 3) - i * i;
            b[i] = seed - i * 7;
        }
        long folded = 17;
        for (var count = -1; count <= 9; count++)
        {
            long accumulated = 0;
            var p = 0;
            for (var i = count; i >= 0; --i)
            {
                accumulated = accumulated * 31 + a[p] - b[p + 1];
                p += 2;
            }
            folded = unchecked(folded * 131 + accumulated);
        }
        return (int)(folded & 0x3fffffff);
    }
}

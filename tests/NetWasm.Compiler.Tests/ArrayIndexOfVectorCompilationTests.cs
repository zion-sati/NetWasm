// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Array.IndexOf<T> of a T whose equality is its bits searches with SpanHelpers' vectorized search, so a program whose
// only search is List<int>.Contains compares four ints at a time (i32x4.eq); a double, which compares by Equals, keeps
// the element-by-element search. Correctness against desktop .NET is ArrayIndexOfCompatibilityCorpusTests'.
public sealed class ArrayIndexOfVectorCompilationTests
{
    private const string Source = """
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public static class Searches
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Find(List<int> values, int value) => values.Contains(value) ? values.IndexOf(value) : -1;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new List<int>();
                for (var index = 0; index < 300; index++)
                {
                    values.Add(index * 3);
                }
                return Searches.Find(values, input * 3) * 1000 + Searches.Find(values, input * 3 + 1);
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void AnIntegerSearchComparesFourElementsAtATime(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ArrayIndexOfVector", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: preset));

        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        Assert.Contains("i32x4.eq", printed.StandardOutput);

        // As desktop .NET computes them: the value found at its index, then a value between two elements not found;
        // one near the end of the list, past every whole vector; and one missing.
        foreach (var (input, expected) in new[] { (0, -1), (7, 6999), (299, 298999), (300, -1001) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32,
                    result.StaticDataEnd));
        }
    }
}

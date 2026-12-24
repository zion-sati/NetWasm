// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A method that compares its argument's class with List<int>, given a List<int> that may be null: a program where no class
// extends List gets a copy that keeps only the comparison's own path, and one where a class does keeps both paths.
public sealed class ExactTypeCopyCompilationTests
{
    // Of 3 and 4: two items counted, or their sum above 100 where they are in another class; 40 for the null list.
    private const int Counted = 42;
    private const int Summed = 147;

    internal static string Source(bool extended) => $$"""
        using System;
        using System.Collections.Generic;

        {{(extended ? "public sealed class Loud<T> : List<T> { }" : "")}}

        public static class EntryPoint
        {
            private static List<int> Make(int input)
            {
                if (input > 100) return null;
                var items = new {{(extended ? "Loud" : "List")}}<int>();
                items.Add(input);
                items.Add(input + 1);
                return items;
            }

            private static int Measure(IEnumerable<int> source)
            {
                if (source.GetType() == typeof(List<int>)) return ((List<int>)source).Count;
                var total = 100;
                foreach (var item in source) total += item;
                return total;
            }

            public static int Run(int input)
            {
                var total = Measure(Make(input));
                try { total += Measure(Make(input + 100)); }
                catch (NullReferenceException) { total += 40; }
                return total;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void TheProgramAnswersAsDotNetDoes(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();

        Assert.Equal(Counted, Run(assets, extended: false, optimization, target));
        Assert.Equal(Summed, Run(assets, extended: true, optimization, target));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyAClassNothingExtendsIsKnownFromItsDeclaredType(bool extended)
    {
        using var assets = TestAssets.Create();
        var program = NetWasmCompiler.Compile(Options(assets, extended, FinalWasmOptimization.O1) with
        {
            OptimizationOverrides = KnownConstantCopyCompilationTests.CopiesOnly,
        }).Program;
        var copies = program.Methods.Values.Concat(program.ConstructedMethods.Values).Select(static body => body.Method)
            .Where(static method => method.Definition.Name == "Measure" && method.KnownArguments?.Arguments is [{ Value: KnownObjectOrNull }]);

        Assert.Equal(extended ? 0 : 1, copies.Count());
    }

    // What no class extends is a fact of the whole program: a class added in an edit, or removed again, gives the module a
    // compile that keeps nothing gives.
    [Fact]
    public void AClassAnEditAddsOrRemovesIsSeen()
    {
        using var assets = TestAssets.Create();
        var units = Path.Combine(assets.Directory, "obj");
        foreach (var extended in new[] { false, true, false })
        {
            var options = Options(assets, extended, FinalWasmOptimization.Oz);
            var plain = NetWasmCompiler.Compile(options).ApplicationModule;
            var kept = NetWasmCompiler.Compile(options with { IntermediateOutputPath = units, CompiledUnits = true }).ApplicationModule;

            Assert.True(plain.AsSpan().SequenceEqual(kept), $"extended {extended}: the module differs from a plain compile");
        }
    }

    private static int Run(TestAssets assets, bool extended, FinalWasmOptimization optimization, WasmTarget target)
    {
        var result = NetWasmCompiler.Compile(Options(assets, extended, optimization) with { Target = target });
        return CompilerTestSupport.ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 3, target, result.StaticDataEnd);
    }

    private static CompilerOptions Options(TestAssets assets, bool extended, FinalWasmOptimization optimization) =>
        new(assets.CompileOptimizedSource("ExactTypes" + extended, Source(extended)), [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: optimization);
}

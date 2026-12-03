// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A method whose function comes out over an engine limit only because of what O3 inlines into it compiles again
// with nothing inlined into it, and runs as before; a method over the limit even then still fails the build with
// the limit's diagnostic. The limits are lowered here so a small program reaches them; a program that fits is
// compiled once, exactly as before.
public sealed class FunctionLimitRecompilationTests
{
    private const int Calls = 64;

    private static readonly string Source = $$"""
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Mix(int x)
            {
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                x = x * 1103515245 + 12345;
                x ^= x >> 11;
                x ^= x << 7;
                return x * 31 + 7;
            }

            public static int Run(int input)
            {
                var x = input;
                {{string.Concat(Enumerable.Repeat("x = Mix(x);\n", Calls))}}
                return x;
            }
        }
        """;

    [Fact]
    public void AMethodOverTheLimitOnlyThroughInliningCompilesWithoutItAndRuns()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FunctionLimitRecompilation", Source);

        var inlined = Compile(assets, assembly, new WasmFunctionLimits());
        var sizes = WasmFunctionSizes.Of(inlined.ApplicationModule);
        var run = sizes["EntryPoint::Run"];
        Assert.DoesNotContain("EntryPoint::Mix", sizes.Keys);
        Assert.True(sizes.Where(static pair => pair.Key != "EntryPoint::Run").Max(static pair => pair.Value) < run - 1,
            "Run, with Mix inlined, must be the program's largest function for this test.");

        var recompiled = Compile(assets, assembly, new WasmFunctionLimits(MaximumBodySize: run - 1));
        var recompiledSizes = WasmFunctionSizes.Of(recompiled.ApplicationModule);

        Assert.True(recompiledSizes["EntryPoint::Run"] < run - 1);
        Assert.Contains("EntryPoint::Mix", recompiledSizes.Keys);
        foreach (var input in new[] { 1, 42, -7 })
        {
            Assert.Equal(Expected(input), ExecuteWithStandardWasiNode(
                recompiled.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, recompiled.StaticDataEnd));
            Assert.Equal(Expected(input), ExecuteWithStandardWasiNode(
                inlined.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, inlined.StaticDataEnd));
        }
    }

    [Fact]
    public void AMethodOverTheLimitWithoutInliningStillFailsTheBuild()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FunctionLimitRecompilationTooLarge", Source);
        var inlined = WasmFunctionSizes.Of(Compile(assets, assembly, new WasmFunctionLimits()).ApplicationModule);
        var others = inlined.Where(static pair => pair.Key != "EntryPoint::Run").Max(static pair => pair.Value);
        var withoutInlining = WasmFunctionSizes.Of(Compile(assets, assembly,
            new WasmFunctionLimits(MaximumBodySize: inlined["EntryPoint::Run"] - 1)).ApplicationModule)["EntryPoint::Run"];
        Assert.True(others < withoutInlining - 1, "Run, without Mix inlined, must still be over the limit below.");

        var error = Assert.Throws<CompilerException>(() => Compile(assets, assembly,
            new WasmFunctionLimits(MaximumBodySize: withoutInlining - 1)));

        Assert.Equal("NW1013", error.Diagnostic.Id);
        Assert.Equal("EntryPoint::Run", error.Diagnostic.Method);
        Assert.EndsWith("limit that browsers and Node enforce; split it into smaller methods", error.Diagnostic.Message,
            StringComparison.Ordinal);
    }

    private static CompilationResult Compile(TestAssets assets, string assembly, WasmFunctionLimits limits)
    {
        using var services = new ServiceCollection().AddSingleton(limits).AddNetWasmCompiler().BuildServiceProvider();
        return services.GetRequiredService<INetWasmCompiler>().Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O3));
    }

    private static int Expected(int input)
    {
        var x = input;
        for (var call = 0; call < Calls; call++)
        {
            unchecked
            {
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                x = x * 1103515245 + 12345;
                x ^= x >> 11;
                x ^= x << 7;
                x = x * 31 + 7;
            }
        }
        return x;
    }
}

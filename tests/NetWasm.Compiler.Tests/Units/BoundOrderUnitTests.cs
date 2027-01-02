// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A field given values the analysis does not follow, each cast to a class of its own, holds one bound a class. The calls on
// it reach the same methods whichever store comes first, and an edit that moves a store gives a clean build's module.
public sealed class BoundOrderUnitTests
{
    private const int Classes = 18;

    private static string Program(bool firstLast)
    {
        string[] stores = ["s_value = (P0)value;", .. Enumerable.Range(1, Classes - 1).Select(static index => $"s_value = (IMarked)(object)(P{index})value;")];
        if (firstLast) stores = [.. stores[1..], stores[0]];
        return $$"""
            public interface IMarked;
            public sealed class Marked : IMarked { public override int GetHashCode() => 7001; }
            public sealed class Made { public override int GetHashCode() => 7002; }
            {{string.Join("\n", Enumerable.Range(0, Classes).Select(static index => $"public class P{index};"))}}
            public static unsafe class EntryPoint
            {
                private static object s_value = "";
                private static readonly object s_marked = new Marked();
                private static readonly object s_made = new Made();
                private static readonly nint[] s_addresses = [(nint)(delegate*<object, void>)&Fill];
                public static int Run(int input) => Hash() + (s_addresses[input] == 0 || s_made == s_marked ? 1 : 0);
                private static int Hash() => s_value.GetHashCode();
                private static void Fill(object value)
                {
                    {{string.Join("\n        ", stores)}}
                }
            }
            """;
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    public void MovingAStoreChangesNoCall(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var lengths = new List<int>();
        foreach (var firstLast in new[] { false, true, false })
        {
            var source = assets.CompileSourceWithCompiler("BoundOrderUnits", Program(firstLast), TestAssets.RepositorySdkVersion, "latest",
                optimize: true, allowUnsafe: true);
            var options = new CompilerOptions(source, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32,
                Optimization: optimization);
            var clean = Compile(new ServiceCollection().AddNetWasmCompiler(), options);
            var again = Compile(new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory),
                options with { IntermediateOutputPath = "BoundOrderUnits", CompiledUnits = optimization == FinalWasmOptimization.O0 });

            Assert.True(clean.AsSpan().SequenceEqual(again), $"first store last {firstLast}: the module differs from a clean build's");
            lengths.Add(clean.Length);
        }
        // Only the method that stores differs, in the order of its instructions.
        Assert.Single(lengths.Distinct());
    }

    private static byte[] Compile(IServiceCollection services, CompilerOptions options)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(options).ApplicationModule;
    }
}

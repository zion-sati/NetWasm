// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// One save often edits several methods. The early cutoff emits each of them against the last compile and patches them
// all into its module, which is then the module a full compile gives.
public sealed class EditedMethodsCutoffTests
{
    private const string Source = """
        public static class EntryPoint
        {
            public static int Run(int input) => First(input) + Second(input) + Third(input);

            private static int First(int input) => input * 3;

            private static int Second(int input) => input * 5;

            private static int Third(int input) => input * 7;
        }
        """;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void EveryEditedMethodIsPatchedAsAFullCompileWould(int edits)
    {
        using var assets = TestAssets.Create();
        const string Name = "edits";
        var memory = new UnitStoreMemory();
        var edited = Source;
        foreach (var (before, after) in new[] { ("input * 3", "input * 4"), ("input * 5", "input * 6"), ("input * 7", "input * 8") }.Take(edits))
            edited = edited.Replace(before, after, StringComparison.Ordinal);

        Compile(assets, memory, Name, Source);
        var (options, module) = Compile(assets, memory, Name, edited);

        Assert.True(module.PatchedLastCompile, memory.InputReport(Name));
        Assert.Contains($"patched {edits} of the last compile's functions", memory.InputReport(Name), StringComparison.Ordinal);
        Assert.True(NetWasmCompiler.Compile(options).ApplicationModule.AsSpan().SequenceEqual(module.ApplicationModule),
            "the patched module differs from a full compile's");
    }

    private static (CompilerOptions Options, ModuleCompilationResult Module) Compile(TestAssets assets, UnitStoreMemory memory,
        string name, string source)
    {
        var options = new CompilerOptions(assets.CompileOptimizedSource("EditedMethods", source), [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O0);
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return (options, services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with
        {
            IntermediateOutputPath = name,
            CompiledUnits = true,
        }));
    }
}

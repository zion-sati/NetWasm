// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.Keeping;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.Extensions.Logging;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A program whose plans are too large to keep still compiles: the build warns, and the next one compiles in full.
public sealed class UnkeptCompileTests
{
    [Fact]
    public void ACompileThatCannotBeKeptIsWholeAndTheNextIsAFullOne()
    {
        using var assets = TestAssets.Create();
        var output = Path.Combine(assets.Directory, "units-of-it");
        var facts = UnitStoreFiles.FactsPath(output);

        Build("first", 1, long.MaxValue, "");
        Assert.True(File.Exists(facts));
        Build("too large", 2, 100, "NW1030");
        Assert.False(File.Exists(facts));
        Assert.Contains("early cutoff: declined (no compile was kept)", Build("the next", 3, long.MaxValue, ""), StringComparison.Ordinal);
        Assert.Contains("early cutoff: patched 1 of", Build("one after it", 4, long.MaxValue, ""), StringComparison.Ordinal);

        string Build(string step, int added, long largest, string warnings)
        {
            var options = new CompilerOptions(assets.CompileOptimizedSource("Unkept", $$"""
                public static class EntryPoint
                {
                    public static int Run(int input) => (int)Twice(input) + {{added}};
                    private static {{(step == "first" ? "int" : "long")}} Twice(int value) => value * 2;
                }
                """), [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0);
            var clean = Compile(options, new WarningLog(), long.MaxValue);
            var log = new WarningLog();
            var built = Compile(options with { IntermediateOutputPath = output, CompiledUnits = true }, log, largest);

            Assert.True(clean.ApplicationModule.AsSpan().SequenceEqual(built.ApplicationModule), $"{step}: the module differs from a clean compile's");
            Assert.Equal(warnings, string.Join(' ', log.Warnings.Select(static warning => warning.Id)));
            return File.ReadAllText(Path.Combine(UnitStoreFiles.Directory(output), "last-inputs.txt"));
        }
    }

    // What an older compiler kept has the names inside its facts, and plans of an older version: it is no compile to patch,
    // and nothing to warn of.
    [Theory]
    [InlineData(28)]
    [InlineData(39)]
    public void ACompileAnOlderCompilerKeptIsLeftWithoutAWarning(int version)
    {
        using var assets = TestAssets.Create();
        var output = Path.Combine(assets.Directory, "units-of-it");
        Build(1);
        var plans = File.ReadAllBytes(UnitStoreFiles.PlansPath(output));
        BinaryPrimitives.WriteInt32LittleEndian(plans.AsSpan(sizeof(int)), version);
        File.WriteAllBytes(UnitStoreFiles.PlansPath(output), plans);
        File.Delete(UnitStoreFiles.TypeSymbolsPath(output));
        File.Delete(UnitStoreFiles.MethodSymbolsPath(output));
        var facts = File.ReadAllText(UnitStoreFiles.FactsPath(output));
        File.WriteAllText(UnitStoreFiles.FactsPath(output), string.Concat("{\"TypeSymbols\":\"AAAA\",\"MethodSymbols\":\"AAAA\",", facts.AsSpan(1)));

        Assert.Contains("early cutoff: declined (the last compile's plans cannot be replayed)", Build(2), StringComparison.Ordinal);
        Assert.Contains("early cutoff: patched 1 of", Build(3), StringComparison.Ordinal);

        string Build(int added)
        {
            var options = new CompilerOptions(assets.CompileOptimizedSource("Older", $$"""
                public static class EntryPoint
                {
                    public static int Run(int input) => input + {{added}};
                }
                """), [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0);
            var log = new WarningLog();
            var built = Compile(options with { IntermediateOutputPath = output, CompiledUnits = true }, log, long.MaxValue);
            Assert.True(Compile(options, new WarningLog(), long.MaxValue).ApplicationModule.AsSpan().SequenceEqual(built.ApplicationModule));
            Assert.Empty(log.Warnings);
            return File.ReadAllText(Path.Combine(UnitStoreFiles.Directory(output), "last-inputs.txt"));
        }
    }

    private static ModuleCompilationResult Compile(CompilerOptions options, WarningLog log, long largest)
    {
        var services = new ServiceCollection().AddNetWasmCompiler();
        services.AddSingleton<ILoggerProvider>(log);
        services.Replace(ServiceDescriptor.Singleton<IUnitPlanSizePolicy>(new Limit(largest)));
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }

    private sealed class Limit(long bytes) : IUnitPlanSizePolicy
    {
        public bool Allows(long length) => length <= bytes;
    }
}

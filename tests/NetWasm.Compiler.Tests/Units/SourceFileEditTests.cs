// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Units;

// An edit that adds, renames or removes a source file: the last compile still serves it, and everything that names a file
// names those the program has now.
public sealed class SourceFileEditTests(HotReloadProgramRunner programs)
{
    private const string Assembly = "SourceFiles";
    private const string Entry = """
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                try { return Checks.Check(input); }
                catch (System.Exception failure) { return failure.StackTrace?.Length ?? 0; }
            }
        }
        """;
    private const string Checks = """
        public static class Checks
        {
            public static int Check(int value) => value > 50 ? throw new System.InvalidOperationException("large") : value * 2;
        }
        """;
    private const string Added = "public static class Added { public static int Hundred(int value) => value > 60 ? throw new System.Exception() : 100; }";
    private const string Calls = """
        public static class Checks
        {
            public static int Check(int value) => value + Added.Hundred(value);
        }
        """;

    private static readonly string[] s_names = ["Entry.cs", "Checks.cs", "Added.cs", "Usings.cs", "Limits.cs"];

    private static readonly (string Name, string Source)[] s_first = [("Entry.cs", Entry), ("Checks.cs", Checks)];

    public static TheoryData<string, (string Name, string Source)[], string> Edits { get; } = new()
    {
        { "a file with a called class is added", [("Entry.cs", Entry), ("Checks.cs", Calls), ("Added.cs", Added)], "an assembly was added, removed or changed shape" },
        { "a file with no code is added", [("Entry.cs", Entry), ("Checks.cs", Checks), ("Usings.cs", "global using System;")], "early cutoff: nothing changed\n" },
        { "a file is renamed", [("Entry.cs", Entry), ("Limits.cs", Checks)], "early cutoff: nothing changed but the lines stack traces name" },
        { "a file is renamed and a body changed", [("Entry.cs", Entry), ("Limits.cs", Checks.Replace("value * 2", "value * 3", StringComparison.Ordinal))], "early cutoff: patched 1 of the last compile's functions, and named the lines" },
        { "a file is removed and its class moved to another", [("Entry.cs", Entry + "\n" + Checks)], "early cutoff: nothing changed but the lines stack traces name" },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void NamesTheFilesTheProgramHas(string name, (string Name, string Source)[] edited, string account)
    {
        using var assets = TestAssets.Create();
        var obj = Path.Combine(assets.Directory, "obj");
        foreach (var files in new[] { s_first, edited })
        {
            foreach (var old in Directory.GetFiles(assets.Directory, "*.cs")) File.Delete(old);
            var options = new CompilerOptions(assets.CompileFilesWithPortablePdb(Assembly, optimize: true, files), [assets.CoreLib],
                "EntryPoint", "Run", [], SourcePaths: Paths(assets, files), Optimization: FinalWasmOptimization.O0)
            { EmitStackTrace = true };
            var plain = NetWasmCompiler.Compile(options);
            using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
            var served = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with { IntermediateOutputPath = obj, CompiledUnits = true });

            Assert.True(plain.ApplicationModule.AsSpan().SequenceEqual(served.ApplicationModule), name);
            Assert.Equal(plain.MethodSymbols!.Bytes, served.MethodSymbols!.Bytes);
            Assert.Equal(plain.TypeSymbols?.Bytes, served.TypeSymbols?.Bytes);
            Assert.Equal(files.Where(file => file.Source.Contains("class", StringComparison.Ordinal)).Select(file => file.Name).Order(StringComparer.Ordinal),
                Named(served.MethodSymbols.Bytes));
        }
        var report = File.ReadAllText(Path.Combine(obj, "netwasm-units", "last-inputs.txt"));
        Assert.True(report.Contains(account, StringComparison.Ordinal), $"{name}: {report}");
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ARunningProgramTakesAClassInANewFile(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(s_first);
        var edit = Compile([("Entry.cs", Entry), ("Checks.cs", Calls), ("Added.cs", Added)]);

        Assert.True(edit.Patch is not null, edit.RestartReason);
        Assert.Equal([6, 103], programs.Run(assets.Directory, target, running, [edit.Patch], 3));

        ModuleCompilationResult Compile(params (string Name, string Source)[] files)
        {
            var options = new CompilerOptions(assets.CompileFilesWithPortablePdb(Assembly, optimize: false, files), [assets.CoreLib], "EntryPoint",
                "Run", [], Target: target, SourcePaths: Paths(assets, files), Optimization: FinalWasmOptimization.O0)
            {
                HotReloadAssemblies = [Assembly],
                Collector = programs.Collector,
                IntermediateOutputPath = Assembly,
                CompiledUnits = true,
            };
            using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
            return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
        }
    }

    private static ImmutableArray<string> Paths(TestAssets assets, (string Name, string Source)[] files) =>
        [.. files.Select(file => Path.Combine(assets.Directory, file.Name))];

    // The files of the test's own that the names of lines give, wherever those lie.
    private static IEnumerable<string> Named(byte[] methodSymbols)
    {
        var text = Encoding.Unicode.GetString(methodSymbols);
        return s_names
            .Where(file => text.Contains(file + ":line ", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
    }
}

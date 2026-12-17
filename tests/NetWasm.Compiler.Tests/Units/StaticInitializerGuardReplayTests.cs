// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A unit relocates its calls to a static initializer guard by symbol, so it restores across a compile that moves the
// guards' functions, while what it recorded holds the index of the compile that recorded it. A compile that replays the
// last one (the early cutoff, and verification of it) gives each guard the last compile's index: a method that reads a
// guarded static calls its own class's initializer, as a full compile would. Here a library's methods read the guarded
// static, and the application, whose edit moves every guard's function, reads none.
public sealed class StaticInitializerGuardReplayTests
{
    private const string Library = """
        public static class Lazy
        {
            public static int Value;

            static Lazy()
            {
                Value = 7;
            }
        }

        public static class Reader
        {
            public static int Read(int input) => Lazy.Value + input;

            public static int Edited(int input) => Lazy.Value * 3;
        }
        """;

    // Edited's body alone changes: the early cutoff serves it from the compile that moved the guards.
    private static readonly string EditedLibrary = Library.Replace("Lazy.Value * 3", "Lazy.Value * 5", StringComparison.Ordinal);

    private const string Application = """
        public static class EntryPoint
        {
            public static int Run(int input) => Reader.Read(input) + Reader.Edited(input);
        }
        """;

    // The application has one more method, so every guard's function moves, and no more data, so the library's units,
    // whose guards keep their addresses, restore as they were.
    private static readonly string MovedApplication = Application.Replace("Reader.Edited(input);",
        "Reader.Edited(input) + Twice(input);\n\n    private static int Twice(int input) => input * 2;",
        StringComparison.Ordinal);

    // Verification replays every method of a compile the cutoff would serve against the last compile; a restored
    // method's guard is the last compile's.
    [Fact]
    public void AReplayedGuardCallsTheLastCompilesInitializer()
    {
        using var assets = TestAssets.Create();
        var units = Path.Combine(assets.Directory, "obj");
        foreach (var (step, application) in new[] { ("cold", Application), ("moved", MovedApplication), ("unchanged", MovedApplication) })
        {
            var options = Options(assets, Library, application);
            var plain = NetWasmCompiler.Compile(options).ApplicationModule;
            var restored = NetWasmCompiler.Compile(options with
            {
                IntermediateOutputPath = units,
                CompiledUnits = true,
                VerifyCompiledUnits = true,
            }).ApplicationModule;

            Assert.True(plain.AsSpan().SequenceEqual(restored), $"{step}: the module differs from a plain compile");
        }
        var report = File.ReadAllText(Path.Combine(units, "netwasm-units", "last-inputs.txt"));
        Assert.Contains("early cutoff: yes", report, StringComparison.Ordinal);
        Assert.Contains("missed 0", File.ReadAllText(Path.Combine(units, "netwasm-units", "last-compile.txt")),
            StringComparison.Ordinal);
    }

    // The early cutoff patches the edited body into the last module: its guard calls the initializer's function there.
    [Fact]
    public void AnEditedMethodsGuardCallsItsInitializerAfterTheGuardsMoved()
    {
        using var assets = TestAssets.Create();
        const string Name = "guards";
        var memory = new UnitStoreMemory();
        foreach (var (step, library, application, served) in new[]
                 {
                     ("cold", Library, Application, false), ("moved", Library, MovedApplication, false),
                     ("edited", EditedLibrary, MovedApplication, true),
                 })
        {
            var options = Options(assets, library, application);
            var plain = NetWasmCompiler.Compile(options).ApplicationModule;
            ModuleCompilationResult module;
            using (var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider())
            {
                module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options with
                {
                    IntermediateOutputPath = Name,
                    CompiledUnits = true,
                });
            }

            Assert.True(served == module.PatchedLastCompile, $"{step}: {memory.InputReport(Name)}");
            Assert.True(plain.AsSpan().SequenceEqual(module.ApplicationModule), $"{step}: the module differs");
        }
    }

    private static CompilerOptions Options(TestAssets assets, string library, string application)
    {
        var compiledLibrary = assets.CompileOptimizedSource("GuardLibrary", library);
        return new(assets.CompileOptimizedSource("GuardReplay", application, compiledLibrary),
            [assets.CoreLib, compiledLibrary], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0);
    }
}

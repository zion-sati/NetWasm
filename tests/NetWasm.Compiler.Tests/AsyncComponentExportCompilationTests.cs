// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using NetWasm.Wit.Bindings;

namespace NetWasm.Compiler.Tests;

// The selected world's asynchronous functions that referenced assemblies implement.
public sealed class AsyncComponentExportCompilationTests
{
    private const string Start = "[async-lift]on-load";
    private const string Callback = "[callback][async-lift]on-load";

    private const string EntryPoint = """
        public static class EntryPoint
        {
            public static int Run(int value) => value;
        }
        """;

    // The library's callback would run with the application's start, so it is not taken either.
    [Fact]
    public void TheApplicationsOwnStartComesBeforeALibrarys()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("PluginLibrary", Lift("Hooks", Start, "") +
            Lift("Callbacks", Callback, "int code, int waitable, int payload"));
        var application = assets.CompileSource("PluginApp", Lift("Hooks", Start, ""), library);

        var export = Assert.Single(NetWasmCompiler.Compile(new CompilerOptions(application, [assets.CoreLib, library], "", "", [],
            WitPath: World(assets, "export on-load: async func();"), WitWorld: "plugin",
            EntryPointKind: CompilerEntryPointKind.Library)).Program.Exports);

        Assert.Equal((Start, "PluginApp"), (export.Name, export.Method.Assembly.Name));
    }

    [Fact]
    public void TwoLibrariesThatImplementOneFunctionAreNamed()
    {
        using var assets = TestAssets.Create();
        var source = Lift("Hooks", "[async-lift]hooks#on-load", "");
        var first = assets.CompileSource("FirstPlugin", source);
        var second = assets.CompileSource("SecondPlugin", source);

        var failure = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(new CompilerOptions(
            assets.CompileSource("PluginApp", EntryPoint, first, second), [assets.CoreLib, first, second], "EntryPoint", "Run", [],
            WitPath: World(assets, "export hooks: interface { on-load: async func(); }"), WitWorld: "plugin")));

        Assert.Equal(DiagnosticCode.ComponentContract, failure.Diagnostic.Code);
        Assert.Contains("component export '[async-lift]hooks#on-load' has conflicting managed bindings in FirstPlugin, SecondPlugin; " +
            "reference one of them", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyTheSelectedWorldsFunctionsAreExported()
    {
        using var assets = TestAssets.Create();
        var options = Plugin(assets, "Task.FromResult(value)", """
            [System.Runtime.InteropServices.WebAssembly.ComponentExport("[async-lift]unused")]
            private static int Unused() => 0;
            """);

        Assert.Empty(NetWasmCompiler.Compile(options with { WitPath = null, WitWorld = null }).Program.Exports);
        var result = NetWasmCompiler.Compile(options);

        Assert.Equal([Start, Callback], result.Program.Exports.Select(static export => export.Name).Order(StringComparer.Ordinal));
        Assert.All(result.Program.Exports, static export => Assert.Equal("PluginLibrary", export.Method.Assembly.Name));
        var exports = WasmModuleInspection.ReadExportNames(result.ApplicationModule);
        Assert.Contains(Start, exports);
        Assert.Contains(Callback, exports);
        Assert.DoesNotContain("[async-lift]unused", exports);
    }

    // The library's edits reach a compile that keeps its methods, and a compile that reuses them gives the whole compile's
    // module.
    [Fact]
    public void ALibrarysEditReachesACompileFromUnits()
    {
        using var assets = TestAssets.Create();
        var units = Path.Combine(assets.Directory, "obj");
        var modules = new List<byte[]>();
        foreach (var body in new[] { "Task.FromResult(value)", "Task.FromResult(value + 1)", "Task.FromResult(value)" })
        {
            var options = Plugin(assets, body, "") with { Optimization = FinalWasmOptimization.O0 };
            var kept = NetWasmCompiler.Compile(options with { IntermediateOutputPath = units, CompiledUnits = true }).ApplicationModule;

            Assert.Equal(NetWasmCompiler.Compile(options).ApplicationModule, kept);
            modules.Add(kept);
        }
        Assert.NotEqual(modules[0], modules[1]);
        Assert.Equal(modules[0], modules[2]);
    }

    private static CompilerOptions Plugin(TestAssets assets, string body, string members)
    {
        var path = World(assets, "export on-load: async func(value: s32) -> s32;");
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var document = services.GetRequiredService<IWitDocumentReader>().Read(path, "plugin");
        var world = new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(document, "plugin");
        var library = assets.CompileSource("PluginLibrary", WitBindingCompositionRoot.Create().Generate(document, world) + $$"""

            public static partial class PluginExports
            {
                public static partial System.Threading.Tasks.Task<int> OnLoad(int value) => System.Threading.Tasks.{{body}};
                {{members}}
            }
            """);
        return new(assets.CompileSource("PluginApp", EntryPoint, library), [assets.CoreLib, library], "EntryPoint", "Run", [],
            WitPath: path, WitWorld: "plugin");
    }

    private static string World(TestAssets assets, string items)
    {
        var path = Path.Combine(assets.Directory, "plugin.wit");
        File.WriteAllText(path, $"package example:plugin; world plugin {{ {items} }} world other {{ export unused: async func(); }}");
        return path;
    }

    private static string Lift(string type, string name, string parameters) => $$"""
        public static class {{type}}
        {
            [System.Runtime.InteropServices.WebAssembly.ComponentExport("{{name}}")]
            private static int OnLoad({{parameters}}) => 0;
        }

        """;
}

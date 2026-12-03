// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The interop manifest lists each JSHost.ImportAsync call the program reaches, with its module name and URL where
// each is a constant, so the build can bind the module before the program starts. Every level lists the same calls:
// parameters are followed through wrappers whether or not a level inlined them, with name and URL kept together.
public sealed class JSHostModuleImportCompilationTests
{
    private const string Program = """
        using System;
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading;
        using System.Threading.Tasks;

        public sealed class Loader
        {
            public Task<JSObject> Load(string name, string url) => JSHost.ImportAsync(name, url);
        }

        public sealed class Importer
        {
            public readonly Task<JSObject> Module;
            public Importer(string name, string url) { Module = JSHost.ImportAsync(name, url); }
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input;

            private static Task<JSObject> Load(string name, string url) => JSHost.ImportAsync(name, url);

            [JSExport("direct")]
            public static async Task Direct() => (await JSHost.ImportAsync("direct", "../_content/Lib/direct.js")).Dispose();

            [JSExport("pairs")]
            public static async Task Pairs()
            {
                (await Load("a", "./a.js")).Dispose();
                (await Load("b", "./b.js")).Dispose();
            }

            [JSExport("local")]
            public static async Task Local()
            {
                var url = "./local.js";
                (await JSHost.ImportAsync("local", url)).Dispose();
            }

            [JSExport("computedUrl")]
            public static async Task ComputedUrl(string suffix) => (await JSHost.ImportAsync("computed", "./" + suffix)).Dispose();

            [JSExport("computedName")]
            public static async Task ComputedName(string name) => (await JSHost.ImportAsync(name, "./named.js")).Dispose();

            [JSExport("instance")]
            public static async Task Instance() => (await new Loader().Load("instance", "./instance.js")).Dispose();

            [JSExport("constructed")]
            public static async Task Constructed() => (await new Importer("constructed", "./constructed.js").Module).Dispose();

            [JSExport("delegated")]
            public static async Task Delegated()
            {
                Func<string, string, CancellationToken, Task<JSObject>> import = JSHost.ImportAsync;
                (await import("delegated", "./delegated.js", default)).Dispose();
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void EveryLevelListsEachCallsConstantModuleNameAndUrl(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ModuleImportFixture", Program);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "EntryPoint", "Run", WasmTarget.Wasm32) with
        { UseJavaScriptExportBoundary = true, Optimization = optimization });

        var imports = result.InteropManifest.ModuleImports;
        var pairs = imports.Select(import => (import.Module, import.Url)).Distinct().Order().ToArray();
        Assert.Equal(
        [
            (null, null),
            (null, "./named.js"),
            ("a", "./a.js"),
            ("b", "./b.js"),
            ("computed", null),
            ("constructed", "./constructed.js"),
            ("direct", "../_content/Lib/direct.js"),
            ("instance", "./instance.js"),
            ("local", "./local.js"),
        ], pairs);
        Assert.Contains(imports, import => import.Module == "direct" && import.Caller.StartsWith("EntryPoint::", StringComparison.Ordinal));
        Assert.Contains(imports, import => import.Module is null && import.Url is null &&
            import.Caller.Contains("delegate", StringComparison.Ordinal));
    }

    // Pay-for-use: a program that never reaches ImportAsync lists nothing.
    [Fact]
    public void AProgramThatNeverImportsAModuleListsNone()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("NoModuleImportFixture", """
            using System.Runtime.InteropServices.JavaScript;
            public static class EntryPoint
            {
                public static int Run(int input) => input;
                [JSExport("global")]
                public static string Global() { using var global = JSHost.GlobalThis; return global.GetTypeOfProperty("document"); }
            }
            """);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "EntryPoint", "Run", WasmTarget.Wasm32) with
        { UseJavaScriptExportBoundary = true });

        Assert.Empty(result.InteropManifest.ModuleImports);
    }
}

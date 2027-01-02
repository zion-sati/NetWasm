// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The interop manifest lists each JSHost.ImportAsync call the program reaches, with its module name and URL where
// each is a constant, so the build can bind the module before the program starts. Every level lists the same calls:
// parameters are followed through wrappers whether or not a level inlined them, with name and URL kept together. A
// parameter the wrapper writes, or a local written through a reference, is not known where the code still does so:
// Prefixed and Redirected listed their callers' URL and the literal stored before the write. An optimized build makes
// the write through a reference a store to the local, and knows what it stored.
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
            private static string? s_last;

            public static int Run(int input) => input;

            private static Task<JSObject> Load(string name, string url) => JSHost.ImportAsync(name, url);

            // The URL it imports is not the one its callers pass.
            private static Task<JSObject> Prefixed(string name, string url)
            {
                url = "./" + url;
                return JSHost.ImportAsync(name, url);
            }

            // Its block stores a literal into the local, then writes it through a reference another block took.
            private static Task<JSObject> Redirected(bool flag)
            {
                var url = "./first.js";
                ref var target = ref url;
                if (flag) url = "./second.js";
                url = "./original.js";
                target = "./redirected.js";
                return JSHost.ImportAsync("redirected", url);
            }

            private static Task<JSObject> Twice(string name, string url)
            {
                _ = JSHost.ImportAsync(name, url);
                return JSHost.ImportAsync(name, url);
            }

            private static Task<JSObject> Deep(string name, string url, int depth) =>
                depth == 0 ? JSHost.ImportAsync(name, url) : Deep(name, url, depth - 1);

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

            [JSExport("prefixed")]
            public static async Task PrefixedCall() => (await Prefixed("prefixed", "prefixed.js")).Dispose();

            [JSExport("redirected")]
            public static async Task RedirectedCall(bool flag) => (await Redirected(flag)).Dispose();

            [JSExport("twice")]
            public static async Task TwiceCall() => (await Twice("twice", "./twice.js")).Dispose();

            [JSExport("deep")]
            public static async Task DeepCall() => (await Deep("deep", "./deep.js", 2)).Dispose();

            [JSExport("assigned")]
            public static async Task Assigned() => (await JSHost.ImportAsync(s_last = "assigned", "./assigned.js")).Dispose();

            [JSExport("chosen")]
            public static async Task Chosen(bool flag) => (await JSHost.ImportAsync(flag ? "x" : "y", "./chosen.js")).Dispose();

            [JSExport("computedThroughWrapper")]
            public static async Task ComputedThroughWrapper(string suffix) => (await Load("wrapped", "./" + suffix)).Dispose();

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
        // The optimizer calls the method behind a delegate that it knows, so the call names its module there.
        var knowsTheDelegate = optimization != FinalWasmOptimization.O0;
        var knowsTheReference = optimization != FinalWasmOptimization.O0;
        Assert.Equal(
        [
            .. knowsTheDelegate ? Array.Empty<(string?, string?)>() : [(null, null)],
            (null, "./chosen.js"),
            (null, "./named.js"),
            ("a", "./a.js"),
            ("assigned", "./assigned.js"),
            ("b", "./b.js"),
            ("computed", null),
            ("constructed", "./constructed.js"),
            ("deep", "./deep.js"),
            .. knowsTheDelegate ? [("delegated", "./delegated.js")] : Array.Empty<(string?, string?)>(),
            ("direct", "../_content/Lib/direct.js"),
            ("instance", "./instance.js"),
            ("local", "./local.js"),
            ("prefixed", null),
            ("redirected", knowsTheReference ? "./redirected.js" : null),
            ("twice", "./twice.js"),
            ("wrapped", null),
        ], pairs);
        Assert.Contains(imports, import => import.Module == "direct" && import.Caller.StartsWith("EntryPoint::", StringComparison.Ordinal));
        Assert.Equal(!knowsTheDelegate, imports.Any(import => import.Module is null && import.Url is null &&
            import.Caller.Contains("delegate", StringComparison.Ordinal)));
    }

    // An edit elsewhere keeps the modules the last compile found; one to a method that names a module finds them again,
    // also where the method loads the strings it loaded before.
    [Fact]
    public void AnEditedProgramListsTheModulesACleanBuildLists()
    {
        using var assets = TestAssets.Create();
        var obj = Path.Combine(assets.Directory, "obj");
        foreach (var (text, module, other, starts) in ((string, string, string, string)[])
        [
            ("one", "first", "second", "no earlier compile"),
            ("one more", "first", "second", "analysis: from the last compile's program"),
            ("one more", "second", "first", "may name a module to JSHost.ImportAsync"),
            ("one more", "third", "first", "may name a module to JSHost.ImportAsync"),
        ])
        {
            var options = CompilerTestSupport.CreateReactorOptions(assets, assets.CompileOptimizedSource("EditedModuleImports", $$"""
                using System.Runtime.InteropServices.JavaScript;
                using System.Threading.Tasks;
                public static class EntryPoint
                {
                    private static string s_note = "";
                    public static int Run(int input) => Text(input).Length + s_note.Length;
                    private static string Text(int input) => input == 1 ? "first" : "{{text}}";
                    private static Task<JSObject> Load(string name) => JSHost.ImportAsync(name, "./module.js");
                    [JSExport("load")]
                    public static Task LoadModule()
                    {
                        s_note = "{{other}}";
                        return Load("{{module}}");
                    }
                }
                """), "EntryPoint", "Run", WasmTarget.Wasm32) with
            { UseJavaScriptExportBoundary = true, Optimization = FinalWasmOptimization.O0 };

            // Comparing whole programs' imports takes over nothing from the last compile, which the report is about.
            var edited = NetWasmCompiler.Compile(options with { IntermediateOutputPath = obj, CompiledUnits = true }, laneVerifiesImportParity: false);

            Assert.Equal(module, Assert.Single(edited.InteropManifest.ModuleImports).Module);
            Assert.Equal(JsonSerializer.Serialize(NetWasmCompiler.Compile(options).InteropManifest), JsonSerializer.Serialize(edited.InteropManifest));
            var report = File.ReadAllText(Path.Combine(obj, "netwasm-units", "last-inputs.txt"));
            Assert.True(report.Contains(starts, StringComparison.Ordinal), report);
        }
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

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The host reads the names of an async import's and export's helpers from the manifest, so the names must be the
// module's, unique, and the same when an edit elsewhere shifts every metadata token.
public sealed class AsyncInteropNameCompilationTests
{
    private const string Interop = """
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;

        UNRELATED

        public static class Host
        {
            [JSImport("load", "a.js")] public static extern Task<int> Load(int input);
            [JSImport("load", "b.js")] public static extern Task<int> LoadOther(int input);
            [JSImport("globalThis.load")] public static extern Task<int> LoadGlobal(int input);

            public static class Nested
            {
                [JSImport("load.all", "a.js")] public static extern ValueTask<string> Load(string input);
            }
        }

        public static class Generic<T>
        {
            public static Task<int> Load(int input) => Host.Load(input);
        }

        public static class EntryPoint
        {
            public static int Run(int input) =>
                Generic<int>.Load(input).IsCompleted | Generic<string>.Load(input).IsCompleted |
                Host.LoadOther(input).IsCompleted | Host.LoadGlobal(input).IsCompleted |
                Host.Nested.Load("x").IsCompleted ? 1 : 0;

            [JSExport("save")] public static async Task<int> Save(int input) => await Host.Load(input);
            [JSExport] public static async Task Store() => await Task.Yield();
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnUnrelatedMethodLeavesTheManifestUnchanged(FinalWasmOptimization optimization)
    {
        var before = Manifest(Interop.Replace("UNRELATED", "", StringComparison.Ordinal), optimization);
        var after = Manifest(Interop.Replace("UNRELATED",
            "public static class Added { public static int One() => 1; public static int Two() => One() + 1; }",
            StringComparison.Ordinal), optimization);

        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(after));
        Assert.Equal(
            [
                "netwasm.async.import.resolve.0.a.js#load",
                "netwasm.async.import.resolve.0.a.js#load.all",
                "netwasm.async.import.resolve.0.b.js#load",
                "netwasm.async.import.resolve.0.globalThis.load",
            ],
            before.Imports.Where(import => import.Name.Contains("load", StringComparison.Ordinal))
                .Select(import => import.ResolveExport!).Order(StringComparer.Ordinal));
        Assert.Equal(["netwasm.async.export.status.Store", "netwasm.async.export.status.save"],
            before.Exports.Select(export => export.StatusExport!).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void OverloadsOfOneFunctionHaveTheirOwnNames()
    {
        var manifest = Manifest("""
            using System.Runtime.InteropServices.JavaScript;
            using System.Threading.Tasks;

            public static class Host
            {
                [JSImport("load", "a.js")] public static extern Task<int> Load(int input);
                [JSImport("load", "a.js")] public static extern Task<int> Load(string input);
            }

            public static class EntryPoint
            {
                public static int Run(int input) =>
                    Host.Load(input).IsCompleted | Host.Load("x").IsCompleted ? 1 : 0;
            }
            """, FinalWasmOptimization.None);

        var loads = manifest.Imports.Where(import => (import.Function ?? import.Name) == "load").ToArray();
        Assert.Equal(
            ["netwasm.async.import.resolve.0.a.js#load", "netwasm.async.import.resolve.1.a.js#load"],
            loads.Select(import => import.ResolveExport!).Order(StringComparer.Ordinal));
        Assert.Equal("i32", Assert.Single(loads, import => import.ResolveExport!.Contains(".0.", StringComparison.Ordinal)).Parameters[0]);
    }

    private static HostInteropManifest Manifest(string source, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("AsyncInteropNameFixture", source);
        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run") with
        {
            UseJavaScriptExportBoundary = true,
            Optimization = optimization,
        });
        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        // Every name the manifest gives is one of the module's exports.
        var exports = WasmModuleInspection.ReadExportNames(result.ApplicationModule);
        Assert.All(
            result.InteropManifest.Imports.SelectMany(import => new[] { import.ResolveExport, import.RejectExport, import.CancelExport })
                .Concat(result.InteropManifest.Exports.SelectMany(export =>
                    new[] { export.StatusExport, export.ResultExport, export.CompleteExport }))
                .OfType<string>(),
            name => Assert.Contains(name, exports));
        return result.InteropManifest;
    }
}

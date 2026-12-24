// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Several methods import one JavaScript function: overloads, methods of a generic class, of another assembly, and a
// [WasmImportLinkage] declaration. The module has an import for each, with names a host can tell apart.
public sealed class SharedJavaScriptFunctionTests
{
    private const string Library = """
        using System.Runtime.InteropServices.JavaScript;

        public static class LibraryHost
        {
            [JSImport("log", "a.js")] public static extern void Log(int value);
            [JSImport("globalThis.log")] public static extern void LogGlobal(int value);
        }
        """;

    private const string App = """
        using System;
        using System.Runtime.InteropServices;
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;

        public static class Host
        {
            [JSImport("log", "a.js")] public static extern void Log(int value);
            [JSImport("log", "a.js")] public static extern void Log(double value);
            [JSImport("log", "a.js")] public static extern void Log(string value);
            [JSImport("log", "a.js")] public static extern Task<int> LogLater(int value);
            [JSImport("globalThis.log")] public static extern void LogGlobal(double value);
            [JSImport("on", "b.js")] public static extern void On(Action<int> callback);
            [JSImport("on", "b.js")] public static extern void On(Action<string> callback);
            LINKED
        }

        public static class Generic<T>
        {
            [JSImport("log", "a.js")] public static extern void Log(long value);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Host.Log(input);
                Host.Log(1.5);
                Host.Log("text");
                Host.LogGlobal(1.5);
                Host.On(static (int value) => Host.Log(value));
                Host.On(static (string value) => Host.Log(value));
                Generic<int>.Log(input);
                Generic<string>.Log(input);
                LibraryHost.Log(input);
                LibraryHost.LogGlobal(input);
                CALL
                return Host.LogLater(input).IsCompleted ? 1 : 0;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None, false)]
    [InlineData(FinalWasmOptimization.None, true)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void EachMethodHasAnImport(FinalWasmOptimization optimization, bool linked)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("SharedFunctionLibrary", Library);
        var assembly = assets.CompileSource("SharedFunctionApp", App
            .Replace("LINKED", linked
                ? """[DllImport("a.js", EntryPoint = "log"), WasmImportLinkage] public static extern void LogUnchanged(int value);"""
                : "", StringComparison.Ordinal)
            .Replace("CALL", linked ? "Host.LogUnchanged(input);" : "", StringComparison.Ordinal), library);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run");
        var result = NetWasmCompiler.Compile(options with
        {
            ReferencePaths = [.. options.ReferencePaths, library],
            UseJavaScriptExportBoundary = true,
            Optimization = optimization,
        });
        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);

        var imports = result.InteropManifest.Imports;
        string[] Names(string module) =>
            [.. imports.Where(import => import.Module == module && (import.Function ?? import.Name).EndsWith("log", StringComparison.Ordinal))
                .Select(import => import.Name)];
        Assert.Equal(linked ? ["log#1", "log#2", "log#3", "log#4", "log#5", "log#6"] : ["log", "log#1", "log#2", "log#3", "log#4", "log#5"],
            Names("a.js"));
        Assert.Equal(["globalThis.log", "globalThis.log#1"], Names(RuntimeAbi.HostModule));
        Assert.Equal(["void(f64)", "void(i32)", "void(i32)", "void(i64)", "void(string)", "i32(i32)"],
            imports.Where(import => import.Module == "a.js").Select(import => $"{import.Result}({string.Join(',', import.Parameters)})")
                .OrderBy(text => text.StartsWith("i32", StringComparison.Ordinal)).ThenBy(text => text, StringComparer.Ordinal));
        // Each callback belongs to its own method's import.
        Assert.Equal([("on", "i32"), ("on#1", "string")], result.InteropManifest.Callbacks
            .Select(callback => (callback.ImportName, Assert.Single(callback.Parameters))).Order());
        // The build accepts the module's imports.
        var declarations = new RawCompilerImportDeclarationBuilder().Build(new(new(result.FunctionImports, result.InteropManifest),
            new(null!, null!, WasmTarget.Wasm32, ImmutableDictionary<RawCanonicalImportIdentity, RawWitImportDeclaration>.Empty)));
        Assert.Equal(imports.Length, declarations.JavaScriptImports.Count);
        Assert.Equal(linked, declarations.RuntimeImports.ContainsKey(new("a.js", "log")));
    }
}

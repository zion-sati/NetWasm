// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A WASI component has no JavaScript host, and its world provides no netwasm.host.v1. A library built for the browser
// still reaches JSHost, JSObject and JSException there, as Avalonia.Browser does; each throws
// PlatformNotSupportedException, as .NET's do without a browser, and the program imports nothing from the host. The
// component's link failed with NW1009 on the host's interop_string_length before. Nothing binds a [JSImport] there
// either: calling one throws the same exception, whatever its shape, as .NET's binding does without a browser.
public sealed class JavaScriptInteropWithoutHostCompilationTests
{
    // NetWasm's own imports in each shape its interop takes, a delegate made from one, a module no build declares, a
    // global function, and the binding .NET's browser binding generator writes for a library built for the browser
    // (reduced to its binding call). Each call throws the message JSHost.GlobalThis throws.
    private const string ImportSource = """
        using System;
        using System.Diagnostics;
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;

        namespace JavaScriptImportsWithoutHost;

        public static class Imports
        {
            [JSImport("answer", "Lib.m")]
            public static extern int Answer();

            [JSImport("label", "Lib.m")]
            public static extern string Label(string name, int value);

            [JSImport("report", "Undeclared.m")]
            public static extern void Report(string value);

            [JSImport("fetch", "Lib.m")]
            public static extern Task<int> FetchAsync();

            [JSImport("subscribe", "Lib.m")]
            public static extern JSSubscription Subscribe(Func<int, int> callback);

            [JSImportPromise("begin", "Lib.m")]
            public static extern JSSubscription Begin(int input, Action<int> resolve, Action reject);

            [JSImport("globalThis.console.log")]
            public static extern void Log(string message);
        }

        public static class Generated
        {
            [JSImport("generated", "Lib.m")]
            [DebuggerNonUserCode]
            public static int Answer()
            {
                JSFunctionBinding.BindJSFunction("generated", "Lib.m", []);
                return 0;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                string? expected = null;
                try { _ = JSHost.GlobalThis; } catch (PlatformNotSupportedException error) { expected = error.Message; }
                Func<int> answer = Imports.Answer;
                Action[] calls =
                [
                    () => Imports.Answer(),
                    () => answer(),
                    () => Imports.Label("name", input),
                    () => Imports.Report("value"),
                    () => Imports.FetchAsync(),
                    () => Imports.Subscribe(value => value + input),
                    () => Imports.Begin(input, _ => { }, () => { }),
                    () => Imports.Log("message"),
                    () => Generated.Answer(),
                ];
                var thrown = 0;
                foreach (var call in calls)
                {
                    try { call(); }
                    catch (PlatformNotSupportedException error) when (error.Message == expected) { thrown++; }
                }
                return expected is not null && thrown == calls.Length ? input + 1 : -1 - thrown;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Runtime.InteropServices.JavaScript;

        namespace JavaScriptInteropWithoutHost;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var unsupported = 0;
                try { JSHost.ImportAsync("app", "./app.mjs"); } catch (PlatformNotSupportedException) { unsupported++; }
                try { JSHost.GlobalThis.SetProperty("name", input.ToString()); } catch (PlatformNotSupportedException) { unsupported++; }
                try { _ = JSHost.GlobalThis.GetPropertyAsString("name"); } catch (PlatformNotSupportedException) { unsupported++; }
                var exception = new JSException("message");
                var stackTrace = exception.StackTrace;
                var equal = exception.Equals(new JSException("message"));
                return unsupported == 3 && stackTrace is null && equal ? input + 1 : -1;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void JavaScriptInteropWithoutAHostThrowsAndImportsNothingFromTheHost(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("JavaScriptInteropWithoutHost" + optimization, Source);
        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], "JavaScriptInteropWithoutHost.EntryPoint",
            "Run", [new("run", "JavaScriptInteropWithoutHost.EntryPoint", "Run")],
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            Optimization: optimization));

        Assert.DoesNotContain(result.FunctionImports, import => import.Module == RuntimeAbi.HostModule);
        Assert.DoesNotContain(result.InteropManifest.Imports, import => import.Module == RuntimeAbi.HostModule);
        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, 41, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void JavaScriptImportsWithoutAHostThrowAndImportNothing(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("JavaScriptImportsWithoutHost", ImportSource);

        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "JavaScriptImportsWithoutHost.EntryPoint", "Run", target));

        Assert.Empty(result.InteropManifest.Imports);
        Assert.DoesNotContain(result.FunctionImports, import =>
            import.Module is RuntimeAbi.HostModule or "Lib.m" or "Undeclared.m" || import.Name.Contains("console"));
        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, 41, target, result.StaticDataEnd));
    }

    // Where a JavaScript host runs the program the same imports are host imports; one without a module calls a global
    // function through the host's module.
    [Fact]
    public void AJavaScriptHostBindsTheSameImports()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("JavaScriptImportsWithoutHost", ImportSource);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "JavaScriptImportsWithoutHost.EntryPoint", "Run", []));

        Assert.Equal(
            ["Lib.m:answer", "Lib.m:begin", "Lib.m:fetch", "Lib.m:generated", "Lib.m:label", "Lib.m:subscribe",
                "Undeclared.m:report", $"{RuntimeAbi.HostModule}:globalThis.console.log"],
            result.InteropManifest.Imports
                .Where(import => import.Module != RuntimeAbi.HostModule ||
                    import.Name.StartsWith("globalThis.", StringComparison.Ordinal))
                .Select(import => $"{import.Module}:{import.Name}").Order(StringComparer.Ordinal));
    }

    // An import is declared the same way whether or not a JavaScript host binds it: one NetWasm's interop does not take
    // stops a component's build as it stops a browser program's.
    [Theory]
    [InlineData("[JSImport(\"each\", \"Lib.m\")] public static extern void Each(Action<ArraySegment<byte>> visit);",
        "JSImport callbacks support")]
    [InlineData("[JSImport(\"answer\")] public static extern int Answer();", "must name a global function")]
    [InlineData("[JSImport(\"answer\", \"Lib.m\")] public extern int Answer();", "bodyless static method")]
    public void AnImportNetWasmsInteropDoesNotTakeStopsAComponentsBuild(string declaration, string reason)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("InvalidImportWithoutHost", $$"""
            using System;
            using System.Runtime.InteropServices.JavaScript;

            public class Imports
            {
                {{declaration}}
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input + 1;
            }
            """);

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(
            CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run")));

        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }
}

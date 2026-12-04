// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A WASI component has no JavaScript host, and its world provides no netwasm.host.v1. A library built for the browser
// still reaches JSHost, JSObject and JSException there, as Avalonia.Browser does; each throws
// PlatformNotSupportedException, as .NET's do without a browser, and the program imports nothing from the host. The
// component's link failed with NW1009 on the host's interop_string_length before.
public sealed class JavaScriptInteropWithoutHostCompilationTests
{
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
}

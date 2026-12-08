// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A component may reference a library built for the browser: the modules it declares reach the interop manifest
// whether or not the program calls them, and only an import the compiled module keeps stops the component build. A
// [JSImport] the program calls keeps none, since a component has no JavaScript host to bind it: calling it throws.
public sealed class ComponentImportModuleCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ADeclaredModuleWhoseImportsTrimmingRemovedDoesNotStopTheComponent(WasmTarget target)
    {
        using var assets = TestAssets.Create();

        var (manifest, validate) = Compile(assets, "input", target);

        Assert.Contains("Lib.m", manifest.ImportModules);
        validate();
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AReachableJavaScriptImportFromADeclaredModuleDoesNotStopTheComponent(WasmTarget target)
    {
        using var assets = TestAssets.Create();

        var (manifest, validate) = Compile(assets, "Library.Answer()", target);

        Assert.Contains("Lib.m", manifest.ImportModules);
        validate();
    }

    [Fact]
    public void AReachableWasmImportLinkageImportStopsTheComponent()
    {
        using var assets = TestAssets.Create();

        var (_, validate) = Compile(assets, "(int)Library.CreateNode((uint)input)", WasmTarget.Wasm32);

        var exception = Assert.Throws<CompilerException>(validate);
        Assert.Equal(DiagnosticCode.ComponentContract, exception.Diagnostic.Code);
        Assert.Contains("'create_node' is imported from 'host_ui', which needs raw WebAssembly output",
            exception.Message);
    }

    // Compiles a component's program whose entry point returns the given expression, beside a library holding a
    // JavaScript import and a [WasmImportLinkage] import, with the library's module declared as a referenced library's
    // would be.
    private static (HostInteropManifest Manifest, Action Validate) Compile(
        TestAssets assets,
        string expression,
        WasmTarget target)
    {
        var assembly = assets.CompileSource(
            "ComponentImportModuleFixture",
            $$"""
            using System.Runtime.InteropServices;
            using System.Runtime.InteropServices.JavaScript;

            public static class Library
            {
                [JSImport("answer", "Lib.m")]
                public static extern int Answer();

                [DllImport("host_ui", EntryPoint = "create_node"), WasmImportLinkage]
                public static extern ulong CreateNode(uint type);
            }

            public static class EntryPoint
            {
                public static int Run(int input) => {{expression}};
            }
            """);
        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "EntryPoint", "Run", target) with
        {
            ImportModules = ["Lib.m"],
        });
        var application = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(application, result.ApplicationModule);
        var request = new ComponentBuildRequest(
            application,
            string.Empty,
            "command.wit",
            null,
            "application.component.wasm",
            target == WasmTarget.Wasm64 ? ComponentTarget.Wasm64Wasi02 : ComponentTarget.Wasm32Wasi02,
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None)
            {
                ImportModules = result.InteropManifest.ImportModules,
            });
        return (result.InteropManifest, Validate);

        void Validate()
        {
            using var services = new ServiceCollection()
                .AddNetWasmCompiler()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            services.GetRequiredService<IComponentImportModuleValidator>().Validate(request);
        }
    }
}

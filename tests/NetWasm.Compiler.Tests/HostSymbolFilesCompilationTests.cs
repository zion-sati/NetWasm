// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A raw module whose host NetWasm writes takes its symbols files from that host, so one that reads type names and no files
// of its own has none of the code that opens files. A module for any other host, and a component, still open them.
public sealed class HostSymbolFilesCompilationTests
{
    private const string Sidecars = "System.Runtime.InteropServices.Sidecars.";
    private const int Unnamed = -1;

    private const string Source = """
        using System;

        namespace NamedTypes;

        public sealed class Short;
        public sealed class MuchLonger;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                object value = input == 0 ? new Short() : new MuchLonger();
                var name = value.GetType().Name;
                return name.StartsWith("type#", StringComparison.Ordinal) ? -1 : name.Length;
            }
        }
        """;

    private const string TracedSource = """
        using System;

        namespace TracedProgram;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                try { throw new InvalidOperationException(); }
                catch (InvalidOperationException error) { return error.StackTrace is null ? 0 : input; }
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ARawModuleTakesItsTypeNamesFromAHostThatGivesThem(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, target);
        var reached = Reached(result);

        Assert.Contains(Sidecars + "HostSidecarFileReader", reached);
        Assert.DoesNotContain(Sidecars + "WasiSidecarFileReader", reached);
        Assert.DoesNotContain("System.Runtime.InteropServices.TimeZones.WasiReadOnlyFileOpener", reached);
        Assert.True(CallsItsHost(result));
        Assert.Equal("Short".Length, Run(assets, result, target, 0, result.TypeSymbols!.Bytes));
        Assert.Equal("MuchLonger".Length, Run(assets, result, target, 1, result.TypeSymbols!.Bytes));
    }

    // A host that someone wrote for a raw module mounts the file and has no call for it. The module must not import one, or
    // that host could not start it.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ARawModuleForAnyOtherHostOpensItsFile(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, target, hostGivesSymbols: false);
        var reached = Reached(result);

        Assert.Contains(Sidecars + "WasiSidecarFileReader", reached);
        Assert.DoesNotContain(Sidecars + "HostSidecarFileReader", reached);
        Assert.False(CallsItsHost(result));
        Assert.Equal("Short".Length, Run(assets, result, target, 0, result.TypeSymbols!.Bytes));
        Assert.Equal("MuchLonger".Length, Run(assets, result, target, 1, result.TypeSymbols!.Bytes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARawModuleRunsOnWithoutAUsableFile(bool hostGivesSymbols)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, WasmTarget.Wasm32, hostGivesSymbols: hostGivesSymbols);

        Assert.Equal(Unnamed, Run(assets, result, WasmTarget.Wasm32, 0, null));
        Assert.Equal(Unnamed, Run(assets, result, WasmTarget.Wasm32, 0, []));
        Assert.Equal(Unnamed, Run(assets, result, WasmTarget.Wasm32, 0, [.. result.TypeSymbols!.Bytes.Take(100)]));
    }

    // The names in a stack trace come from a file of their own, which the program gets the same way.
    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void StackTraceNamesComeFromTheHostOnlyWhenItGivesThem(WasmTarget target, bool hostGivesSymbols)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("TracedProgram", TracedSource);
        var result = NetWasmCompiler.Compile(CreateReactorOptions(assets, assembly, "TracedProgram.EntryPoint", "Run", target) with
        {
            EmitStackTrace = true,
            UseJavaScriptExportBoundary = true,
            HostGivesSymbols = hostGivesSymbols,
        });
        var reached = Reached(result);

        Assert.NotNull(result.MethodSymbols);
        Assert.Equal(hostGivesSymbols, reached.Contains(Sidecars + "HostSidecarFileReader"));
        Assert.Equal(!hostGivesSymbols, reached.Contains(Sidecars + "WasiSidecarFileReader"));
        Assert.Equal(hostGivesSymbols, CallsItsHost(result));
    }

    // A component has no JavaScript host, whatever the option says.
    [Fact]
    public void AComponentOpensItsFile()
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, WasmTarget.Wasm32, rawModule: false);
        var reached = Reached(result);

        Assert.Contains(Sidecars + "WasiSidecarFileReader", reached);
        Assert.DoesNotContain(Sidecars + "HostSidecarFileReader", reached);
        Assert.False(CallsItsHost(result));
    }

    // The code that a build keeps for the next one is not used for the other way to read the names.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingWhereNamesComeFromCompilesAgain(bool hostGivesSymbols)
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, WasmTarget.Wasm32, rawModule: true, hostGivesSymbols) with { Optimization = FinalWasmOptimization.O0 };
        var cold = NetWasmCompiler.Compile(options).ApplicationModule;
        var kept = options with { CompiledUnits = true, IntermediateOutputPath = Path.Combine(assets.Directory, "units") };

        var other = NetWasmCompiler.Compile(kept with { HostGivesSymbols = !hostGivesSymbols }).ApplicationModule;

        Assert.NotEqual(cold, other);
        Assert.Equal(cold, NetWasmCompiler.Compile(kept).ApplicationModule);
    }

    private static CompilationResult Compile(TestAssets assets, WasmTarget target, bool rawModule = true, bool hostGivesSymbols = true) =>
        NetWasmCompiler.Compile(Options(assets, target, rawModule, hostGivesSymbols));

    private static CompilerOptions Options(TestAssets assets, WasmTarget target, bool rawModule, bool hostGivesSymbols) =>
        CreateReactorOptions(assets, assets.CompileSource("NamedTypes", Source), "NamedTypes.EntryPoint", "Run", target) with
        {
            EmitTypeNames = true,
            UseJavaScriptExportBoundary = rawModule,
            HostGivesSymbols = hostGivesSymbols,
        };

    private static bool CallsItsHost(CompilationResult result) =>
        result.InteropManifest.Imports.Any(static import => import.Name == "symbols_read");

    private static HashSet<string> Reached(CompilationResult result) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.DeclaringType.FullName)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    private static int Run(TestAssets assets, CompilationResult result, WasmTarget target, int input, byte[]? typeSymbols) =>
        ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd,
            ImmutableDictionary<string, string>.Empty, timeZoneAssetPath: null, typeSymbols: typeSymbols);
}

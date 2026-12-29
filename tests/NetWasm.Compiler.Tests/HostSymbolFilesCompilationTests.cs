// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A raw module takes its symbols files from its JavaScript host, so one that reads type names and no files of its own has
// none of the code that opens files. A component still opens them.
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

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ARawModuleTakesItsTypeNamesFromItsHost(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, target, rawModule: true);
        var reached = Reached(result);

        Assert.Contains(Sidecars + "HostSidecarFileReader", reached);
        Assert.DoesNotContain(Sidecars + "WasiSidecarFileReader", reached);
        Assert.DoesNotContain("System.Runtime.InteropServices.TimeZones.WasiReadOnlyFileOpener", reached);
        Assert.Equal("Short".Length, Run(assets, result, target, 0, result.TypeSymbols!.Bytes));
        Assert.Equal("MuchLonger".Length, Run(assets, result, target, 1, result.TypeSymbols!.Bytes));
    }

    [Fact]
    public void ARawModuleRunsOnWithoutAUsableFile()
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, WasmTarget.Wasm32, rawModule: true);

        Assert.Equal(Unnamed, Run(assets, result, WasmTarget.Wasm32, 0, null));
        Assert.Equal(Unnamed, Run(assets, result, WasmTarget.Wasm32, 0, []));
        Assert.Equal(Unnamed, Run(assets, result, WasmTarget.Wasm32, 0, [.. result.TypeSymbols!.Bytes.Take(100)]));
    }

    [Fact]
    public void AComponentOpensItsFile()
    {
        using var assets = TestAssets.Create();
        var reached = Reached(Compile(assets, WasmTarget.Wasm32, rawModule: false));

        Assert.Contains(Sidecars + "WasiSidecarFileReader", reached);
        Assert.DoesNotContain(Sidecars + "HostSidecarFileReader", reached);
    }

    private static CompilationResult Compile(TestAssets assets, WasmTarget target, bool rawModule) => NetWasmCompiler.Compile(
        CreateReactorOptions(assets, assets.CompileSource("NamedTypes", Source), "NamedTypes.EntryPoint", "Run", target) with
        {
            EmitTypeNames = true,
            UseJavaScriptExportBoundary = rawModule,
        });

    private static HashSet<string> Reached(CompilationResult result) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.DeclaringType.FullName)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    private static int Run(TestAssets assets, CompilationResult result, WasmTarget target, int input, byte[]? typeSymbols) =>
        ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd,
            ImmutableDictionary<string, string>.Empty, timeZoneAssetPath: null, typeSymbols: typeSymbols);
}

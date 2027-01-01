// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A program whose JavaScript host takes console output hands it over with one call, and has none of the code that opens
// WASI's streams, waits for them and closes them. Any other program writes to the streams, with the same text.
public sealed class HostOutputCompilationTests
{
    private const string Output = "System.Runtime.InteropServices.Output.";
    private const string Text = "one\ntwo \u00e9 \u20ac \ud83d\ude00\n\nthree\n";

    private const string Source = """
        using System;
        using System.IO;

        namespace Writes;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                if (input == 0) return 7;
                Console.WriteLine("one");
                Console.Write("two \u00e9 \u20ac \ud83d\ude00\n");
                Console.Write("");
                Console.Out.Flush();
                Console.Error.Write("not for standard output");
                Console.WriteLine();
                using (var stream = Console.OpenStandardOutput())
                {
                    stream.Write(new byte[0], 0, 0);
                    stream.Write("xthree\ny"u8.ToArray(), 1, 6);
                }
                if (input == 2) Console.Write(new string('z', 200_000));
                return input;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void TheProgramWritesWhereItsHostTakesIt(WasmTarget target, bool hostTakesOutput)
    {
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(Options(assets, target, hostTakesOutput));
        var reached = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.DeclaringType.FullName).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(hostTakesOutput, reached.Contains(Output + "HostOutput"));
        Assert.Equal(!hostTakesOutput, reached.Any(static type => type?.StartsWith(Output + "Wasi", StringComparison.Ordinal) == true));
        Assert.Equal(hostTakesOutput, result.InteropManifest.Imports.Any(static import => import.Name == "output_write"));
        Assert.Equal(Text, Run(assets, result, target, 1));
        Assert.Equal(Text + new string('z', 200_000), Run(assets, result, target, 2));
        Assert.Empty(Run(assets, result, target, 0));
    }

    // A component has no JavaScript host, whatever the option says.
    [Fact]
    public void AComponentWritesToItsStreams()
    {
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(Options(assets, WasmTarget.Wasm32, hostTakesOutput: true) with { UseJavaScriptExportBoundary = false });

        Assert.DoesNotContain(result.InteropManifest.Imports, static import => import.Name == "output_write");
        Assert.Equal(Text, Run(assets, result, WasmTarget.Wasm32, 1));
    }

    // The code that a build keeps for the next one is not used for the other way to write.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingWhereOutputGoesCompilesAgain(bool hostTakesOutput)
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, WasmTarget.Wasm32, hostTakesOutput) with { Optimization = FinalWasmOptimization.O0 };
        var cold = NetWasmCompiler.Compile(options).ApplicationModule;
        var kept = options with { CompiledUnits = true, IntermediateOutputPath = Path.Combine(assets.Directory, "units") };

        var other = NetWasmCompiler.Compile(kept with { HostTakesOutput = !hostTakesOutput }).ApplicationModule;

        Assert.NotEqual(cold, other);
        Assert.Equal(cold, NetWasmCompiler.Compile(kept).ApplicationModule);
    }

    private static string Run(TestAssets assets, CompilationResult result, WasmTarget target, int input) =>
        ExecuteWithStandardWasiNodeCapturingOutput(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd);

    private static CompilerOptions Options(TestAssets assets, WasmTarget target, bool hostTakesOutput) =>
        CreateReactorOptions(assets, assets.CompileSource("Writes", Source), "Writes.EntryPoint", "Run", target) with
        {
            UseJavaScriptExportBoundary = true,
            HostTakesOutput = hostTakesOutput,
        };
}

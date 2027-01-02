// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A program in a JavaScript host waits for files that come later, unless the build knows that they answer at once. A host
// that answers later all the same is an error that says so. The host of these tests never finishes opening
// its file; it has a directory because it is given another file.
public sealed class HostFilesAnswerCompilationTests
{
    private const int Pending = 1;
    private const int WaitRefused = 2;
    private const int LateForThisBuild = 3;

    private const string Source = """
        using System;
        using System.IO;
        using System.Threading.Tasks;

        namespace LateFile;

        public static class EntryPoint
        {
            private const string Path = "/netwasm-sidecars/later";

            public static int Run(int input)
            {
                try
                {
                    Task work = input switch
                    {
                        0 => File.ReadAllTextAsync(Path),
                        1 => File.ReadAllBytesAsync(Path),
                        2 => FirstLine(),
                        3 => File.WriteAllTextAsync(Path, "a"),
                        4 => Task.FromResult(File.ReadAllText(Path)),
                        _ => new FileStream(Path, FileMode.Open).ReadAsync(new byte[1], 0, 1),
                    };
                    if (!work.IsCompleted) return 1;
                    work.GetAwaiter().GetResult();
                    return 4;
                }
                catch (PlatformNotSupportedException error)
                {
                    return error.Message.Contains("NetWasmJavaScriptModule") && error.Message.Contains("wasi:filesystem/preopens")
                        ? 3
                        : error.Message.Contains("use an async method") ? 2 : 5;
                }
            }

            private static async Task FirstLine()
            {
                await foreach (var line in File.ReadLinesAsync(Path)) return;
            }
        }
        """;

    [Theory]
    [InlineData(false, new[] { Pending, Pending, Pending, Pending, WaitRefused, WaitRefused })]
    [InlineData(true, new[]
    {
        LateForThisBuild, LateForThisBuild, LateForThisBuild, LateForThisBuild, LateForThisBuild, LateForThisBuild,
    })]
    public void AFileThatComesLaterIsWaitedForOrRefused(bool atOnce, int[] expected)
    {
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(Options(assets, atOnce));

        Assert.Equal(expected, Enumerable.Range(0, expected.Length).Select(input => ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd,
            ImmutableDictionary<string, string>.Empty, timeZoneAssetPath: null, typeSymbols: [0])));
        Assert.Equal(!atOnce, result.Program.Methods.Values.Any(static body =>
            body.Method.DeclaringType.FullName == "System.Runtime.InteropServices.FileSystem.WasiWaitingFileOpener"));
    }

    // The code that a build keeps for the next one is not used for the other way to wait.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingHowFilesAnswerCompilesAgain(bool atOnce)
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, atOnce) with { Optimization = FinalWasmOptimization.O0 };
        var cold = NetWasmCompiler.Compile(options).ApplicationModule;
        var kept = options with { CompiledUnits = true, IntermediateOutputPath = Path.Combine(assets.Directory, "units") };

        var other = NetWasmCompiler.Compile(kept with { HostFilesAnswerAtOnce = !atOnce }).ApplicationModule;

        Assert.NotEqual(cold, other);
        Assert.Equal(cold, NetWasmCompiler.Compile(kept).ApplicationModule);
    }

    private static CompilerOptions Options(TestAssets assets, bool atOnce) =>
        CreateReactorOptions(assets, assets.CompileSource("LateFile", Source), "LateFile.EntryPoint", "Run") with
        {
            UseJavaScriptExportBoundary = true,
            HostFilesAnswerAtOnce = atOnce,
        };
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.ComponentModel;

// NetWasmRelaxedSimd end to end: tests/end-to-end/relaxed-simd's program, linked and optimized as a plain core module, uses
// the relaxed instructions only when the option is on, and gives results its .NET documentation allows in Node.js and
// Wasmtime. tests/end-to-end/relaxed-simd/run.sh runs the same program in the browsers too.
public sealed partial class RelaxedSimdCompilationTests
{
    private static readonly string[] Relaxed =
    [
        "f32x4.relaxed_madd", "f32x4.relaxed_max", "f32x4.relaxed_min", "f32x4.relaxed_nmadd", "f64x2.relaxed_madd",
        "f64x2.relaxed_max", "f64x2.relaxed_min", "f64x2.relaxed_nmadd", "i16x8.relaxed_dot_i8x16_i7x16_s",
        "i16x8.relaxed_laneselect", "i16x8.relaxed_q15mulr_s", "i32x4.relaxed_dot_i8x16_i7x16_add_s",
        "i32x4.relaxed_laneselect", "i32x4.relaxed_trunc_f32x4_s", "i32x4.relaxed_trunc_f32x4_u",
        "i32x4.relaxed_trunc_f64x2_s_zero", "i32x4.relaxed_trunc_f64x2_u_zero", "i64x2.relaxed_laneselect",
        "i8x16.relaxed_laneselect", "i8x16.relaxed_swizzle",
    ];

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public async Task EachRelaxedResultIsOneItsDocumentationAllows(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();

        var module = await Build(assets, optimization, relaxed: true);

        Assert.Equal(Relaxed, await RelaxedInstructions(module));
        var output = await RunEngines(assets, module);
        Assert.Matches(@"^node \S+: PASS failures=0x0 choices=0x[0-9a-f]+\nwasmtime [^\n]+: PASS failures=0x0 choices=0x[0-9a-f]+\n$", output);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public async Task WithoutTheOptionEveryEngineGivesOneResult(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();

        var module = await Build(assets, optimization, relaxed: false);

        Assert.Empty(await RelaxedInstructions(module));
        var output = await RunEngines(assets, module);
        Assert.Matches(@"^node \S+: PASS failures=0x0 choices=0x0\nwasmtime [^\n]+: PASS failures=0x0 choices=0x0\n$", output);
    }

    private static async Task<string> Build(TestAssets assets, FinalWasmOptimization optimization, bool relaxed)
    {
        var fixture = Fixture(assets);
        var wit = Path.Combine(fixture, "wit");
        var overrides = new WasmOptimizationOverrides(RelaxedSimd: relaxed);
        var assembly = assets.CompileOptimizedSource("RelaxedSimd", await File.ReadAllTextAsync(Path.Combine(fixture, "RelaxedSimd.cs")));
        var compiled = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], string.Empty, string.Empty, [],
            WitPath: wit, EntryPointKind: CompilerEntryPointKind.Library, Optimization: optimization)
        {
            PlainCoreModule = true,
            OptimizationOverrides = overrides,
        });
        var application = Path.Combine(assets.Directory, "application.wasm");
        var layout = Path.Combine(assets.Directory, "runtime-layout.json");
        var runtime = Path.Combine(assets.Directory, "runtime.wasm");
        var module = Path.Combine(assets.Directory, "relaxed-simd.wasm");
        await File.WriteAllBytesAsync(application, compiled.ApplicationModule);
        RuntimeLayoutFiles.Write(layout, compiled);
        await Run(TestBash.Executable, Path.Combine(assets.Root, "eng", "build-netwasm-runtime.sh"), "--runtime-layout", layout,
            "--output", runtime, "--target", "wasm32", "--configuration", "release",
            "--plain-core-module");
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        services.GetRequiredService<IComponentPackager>().Package(new(application, wit, null, module,
            ComponentTarget.Wasm32Wasi02, runtime, Optimization: optimization)
        {
            PlainCoreModule = true,
            OptimizationOverrides = overrides,
        });
        return module;
    }

    private static async Task<string[]> RelaxedInstructions(string module) =>
        [.. RelaxedInstruction().Matches(await Run("wasm-tools", "print", module)).Select(match => match.Value)
            .Distinct().Order(StringComparer.Ordinal)];

    private static Task<string> RunEngines(TestAssets assets, string module) =>
        Run("node", Path.Combine(Fixture(assets), "run-engines.mjs"), module, "node", "wasmtime");

    private static string Fixture(TestAssets assets) => Path.Combine(assets.Root, "tests", "end-to-end", "relaxed-simd");

    private static async Task<string> Run(string executable, params string[] arguments)
    {
        var start = new ProcessStartInfo(executable, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{executable} did not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await ProcessExits.WithinLimit(process, $"{executable} {string.Join(' ', arguments)}");
        Assert.True(process.ExitCode == 0, await output + await error);
        return await output;
    }

    [GeneratedRegex(@"[if]\d+x\d+\.relaxed_\w+")]
    private static partial Regex RelaxedInstruction();
}

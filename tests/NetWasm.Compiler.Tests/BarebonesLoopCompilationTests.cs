// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A barebones program's loops compile at every level, though its library has none of the types that loop rewrites call, and
// return what they return on desktop .NET.
public sealed class BarebonesLoopCompilationTests
{
    private static readonly int[] Elements = [0, 1, 3, 4, 7, 16, 33, 64, 79];

    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O2, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Os, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void LoopsReturnWhatTheyReturnOnDesktop(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var program = "#nullable enable\n" +
            File.ReadAllText(Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", "BarebonesLoops.cs")) + """

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => BarebonesLoops.Run(input);
            }
            """;
        var compiled = BarebonesModule.Compile(
            assets.CompileSourceWithoutCoreLib("BarebonesLoops", program, library), [library], optimization, target);
        int[] inputs =
        [
            .. Enumerable.Range(0, BarebonesLoops.Count)
                .SelectMany(static loop => Elements.Select(elements => elements << 5 | loop)),
        ];

        var results = BarebonesModule.Call(compiled, assets.Directory,
            [.. inputs.Select(static input => new object[] { "run", input })]).Results;

        Assert.Equal(inputs.Select(static input => $"{input & 31} of {input >> 5}: {BarebonesLoops.Run(input)}"),
            inputs.Zip(results, static (input, result) => $"{input & 31} of {input >> 5}: {result}"));
    }
}

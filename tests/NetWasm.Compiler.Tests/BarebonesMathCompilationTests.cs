// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Math, MathF, BitOperations and BinaryPrimitives of a barebones program, which are CoreLib's.
public sealed class BarebonesMathCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void MathReturnsWhatItReturnsOnDesktop(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var source = "#nullable enable annotations\n" +
            File.ReadAllText(Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", "BarebonesMath.cs")) + """

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => BarebonesMath.Run(input);
            }
            """;
        var inputs = Enumerable.Range(0, 4096).ToArray();

        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesMath", source, library), [library], optimization, target,
            ("NetWasm.Math", NativeTestArchive.BuildMath(assets, target)));

        var run = BarebonesModule.Call(compiled, assets.Directory, [.. inputs.Select(static input => new object[] { "run", input })]);
        Assert.Equal(inputs.Select(static input => $"{input}: {BarebonesMath.Run(input)}"),
            inputs.Zip(run.Results, static (input, result) => $"{input}: {result}"));
        Assert.Empty(run.Imports);
    }

    // They are single instructions, or a few, so the module has no function for them and no C library.
    [Theory]
    [InlineData("Math.Max(value, 1)", "f64.max")]
    [InlineData("Math.Sqrt(value)", "f64.sqrt")]
    [InlineData("Math.Floor(value)", "f64.floor")]
    [InlineData("Math.Abs(value)", "f64.abs")]
    [InlineData("System.Numerics.BitOperations.PopCount((uint)value)", "i32.popcnt")]
    public void WhatWebAssemblyHasIsAnInstruction(string expression, string instruction)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();

        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesInstruction", $$"""
            using System;
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static double Run(double value) => {{expression}};
            }
            """, library), [library], FinalWasmOptimization.Oz);

        Assert.Contains(instruction, BarebonesModule.Text(compiled, assets.Directory));
        Assert.True(compiled.ApplicationModule.Length < 80, $"{compiled.ApplicationModule.Length} bytes");
    }

    [Theory]
    [InlineData("Math.Round(value, 2)")]
    [InlineData("Math.Round(value, 2, MidpointRounding.AwayFromZero)")]
    [InlineData("MathF.Round((float)value, 2)")]
    public void RoundingToDigitsNamesWhatToWrite(string expression)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var assembly = assets.CompileSourceWithoutCoreLib("BarebonesDigits", $$"""
            using System;
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static double Run(double value) => {{expression}};
            }
            """, library);

        var error = Assert.Throws<CompilerException>(() => BarebonesModule.Compile(assembly, [library], FinalWasmOptimization.Oz));

        Assert.Contains("multiply by a power of ten, round, and divide", error.Message);
    }
}

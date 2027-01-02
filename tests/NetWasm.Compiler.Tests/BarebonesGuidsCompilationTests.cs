// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The Guid of a barebones program, which is CoreLib's code.
public sealed class BarebonesGuidsCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void GuidsReturnWhatTheyReturnOnDesktop(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var source = File.ReadAllText(Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", "BarebonesGuids.cs")) + """

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => BarebonesGuids.Run(input);
            }
            """;
        var inputs = Enumerable.Range(0, 2048).ToArray();

        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesGuids", source, library), [library], optimization, target);

        var run = BarebonesModule.Call(compiled, assets.Directory, [.. inputs.Select(static input => new object[] { "run", input })]);
        Assert.Equal(inputs.Select(static input => $"{input}: {BarebonesGuids.Run(input)}"),
            inputs.Zip(run.Results, static (input, result) => $"{input}: {result}"));
        Assert.Empty(run.Imports);
    }

    [Fact]
    public void AModuleMakesARandomGuid()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesRandomGuid", $$"""
            using System;
            using System.Runtime.InteropServices;

            public static unsafe class Program
            {
                [DllImport("wasi_snapshot_preview1", EntryPoint = "random_get"), WasmImportLinkage]
                private static extern int ReadRandom(byte* bytes, nuint length);

                private static Guid NewGuid()
                {
                    Span<byte> bytes = stackalloc byte[16];
                    fixed (byte* first = bytes) ReadRandom(first, 16);
                    {{Version4}}
                    return new Guid(bytes);
                }

                [UnmanagedCallersOnly(EntryPoint = "_start")]
                public static void Start() { {{RequireVersion4}} }
            }
            """, library), [library], FinalWasmOptimization.Oz);

        Assert.Equal("", BarebonesModule.RunCommandInWasmtime(compiled, assets.Directory));
    }

    [Fact]
    public void AComponentMakesARandomGuid()
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesRandomGuid", $$"""
            using System;
            using System.Runtime.InteropServices;

            public static class Program
            {
                [DllImport("wasi:random/random@0.3.2", EntryPoint = "get-random-u64"), WasmImportLinkage]
                private static extern ulong GetRandom();

                private static Guid NewGuid()
                {
                    Span<ulong> random = [GetRandom(), GetRandom()];
                    Span<byte> bytes = MemoryMarshal.AsBytes(random);
                    {{Version4}}
                    return new Guid(bytes);
                }

                [UnmanagedCallersOnly(EntryPoint = "wasi:cli/run@0.3.2#run")]
                public static int Run() { {{RequireVersion4}} return 0; }
            }
            """, library), [library], FinalWasmOptimization.Oz);

        Assert.Equal("", BarebonesModule.RunComponentInWasmtime(compiled, assets));
    }

    // Nothing random is behind them, so C# says that they are not there.
    [Theory]
    [InlineData("NewGuid")]
    [InlineData("CreateVersion7")]
    public void AGuidHasNoRandomNumbers(string member)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();

        var error = Assert.ThrowsAny<Exception>(() => assets.CompileSourceWithoutCoreLib("BarebonesNoRandom",
            $$"""public static class Exports { public static int Run() => System.Guid.{{member}}().Version; }""", library));

        Assert.Contains($"'Guid' does not contain a definition for '{member}'", error.Message);
    }

    // The one text that .NET reads and a barebones program doesn't.
    [Theory]
    [InlineData("", 1)]
    [InlineData(" ", 0)]
    public void SpacesInsideTheFormatXAreNotRead(string space, int expected)
    {
        var text = $"{{0xca761232,{space}0xed42,0x11ce,{{0xba,0xcd,0x00,0xaa,0x00,0x57,0xb2,0x23}}}}";
        Assert.True(Guid.TryParse(text, out _));
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var compiled = BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesGuidSpaces", $$"""
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run() => System.Guid.TryParse("{{text}}", out _) ? 1 : 0;
            }
            """, library), [library], FinalWasmOptimization.Oz);

        Assert.Equal([$"{expected}"], BarebonesModule.Call(compiled, assets.Directory, ["run"]).Results);
    }

    private const string Version4 = "bytes[7] = (byte)(bytes[7] & 0x0F | 0x40); bytes[8] = (byte)(bytes[8] & 0x3F | 0x80);";

    private const string RequireVersion4 =
        "Guid one = NewGuid(); if (one == NewGuid() || one.Version != 4 || one.Variant is < 8 or > 11) Guid.Parse(default(ReadOnlySpan<char>));";
}

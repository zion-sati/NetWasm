// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.BarebonesLibraryProgram;

namespace NetWasm.Compiler.Tests;

// The 128-bit vectors of the System library of a barebones program, and the loops that become vector code.
public sealed class BarebonesVectorCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O2, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Os, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void VectorsHoldWhatTheyHoldOnDesktop(FinalWasmOptimization optimization, WasmTarget target) =>
        AssertSame(nameof(BarebonesVectors), BarebonesVectors.Run, Inputs(BarebonesVectors.Count), optimization, target);

    // Desktop .NET has no PackedSimd, so these are WebAssembly's own rules.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void PackedSimdIsTheInstructions(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System.Runtime.InteropServices;
            using System.Runtime.Intrinsics;
            using System.Runtime.Intrinsics.Wasm;
            public static class Exports
            {
                [UnmanagedCallersOnly(EntryPoint = "supported")] public static int Supported() => (PackedSimd.IsSupported ? 1 : 0) + (RelaxedSimd.IsSupported ? 2 : 0);
                [UnmanagedCallersOnly(EntryPoint = "lane")] public static int Lane(int value) => (int)PackedSimd.ExtractScalar(PackedSimd.Splat((byte)value), 3);
                [UnmanagedCallersOnly(EntryPoint = "saturate")]
                public static int Saturate(int value) => (int)PackedSimd.ExtractScalar(PackedSimd.AddSaturate(PackedSimd.Splat((byte)value), PackedSimd.Splat((byte)200)), 0);
                [UnmanagedCallersOnly(EntryPoint = "dot")]
                public static int Dot(int value) => PackedSimd.Dot(PackedSimd.Splat((short)value), Vector128.Create(1, 2, 3, 4, 5, 6, 7, 8)).GetElement(3);
                [UnmanagedCallersOnly(EntryPoint = "swizzle")]
                public static int Swizzle(int at) => PackedSimd.Swizzle(Vector128<byte>.Indices + Vector128<byte>.One, PackedSimd.Splat((byte)at)).ToScalar();
                [UnmanagedCallersOnly(EntryPoint = "bits")] public static int Bits(int below) => PackedSimd.Bitmask(PackedSimd.CompareLessThan(Vector128<int>.Indices, PackedSimd.Splat(below)));
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesPackedSimd", Source, optimization);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            ["supported"], ["lane", 300], ["saturate", 50], ["saturate", 60], ["dot", 3], ["swizzle", 4], ["swizzle", 16], ["bits", 3]).Results;

        Assert.Equal(["1", "44", "250", "255", "45", "5", "0", "7"], results);
    }

    // .NET throws in each of these.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALaneOrMemoryThatIsNotThereStopsTheProgram(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System;
            using System.Runtime.InteropServices;
            using System.Runtime.Intrinsics;
            using System.Runtime.Intrinsics.Wasm;
            public static class Exports
            {
                private static readonly int[] s_values = [1, 2, 3, 4, 5];
                [UnmanagedCallersOnly(EntryPoint = "get")] public static int Get(int at) => Vector128<int>.Indices.GetElement(at);
                [UnmanagedCallersOnly(EntryPoint = "item")] public static int Item(int at) => Vector128<int>.Indices[at];
                [UnmanagedCallersOnly(EntryPoint = "with")] public static int With(int at) => Vector128<int>.Zero.WithElement(at, 7).GetElement(3);
                [UnmanagedCallersOnly(EntryPoint = "create")] public static int Create(int at) => Vector128.Create(s_values, at).ToScalar();
                [UnmanagedCallersOnly(EntryPoint = "span")] public static int Span(int length) => Vector128.Create<int>(s_values.AsSpan(0, length)).ToScalar();
                [UnmanagedCallersOnly(EntryPoint = "copy")] public static int Copy(int at) { Vector128<int>.One.CopyTo(s_values, at); return s_values[1]; }
                [UnmanagedCallersOnly(EntryPoint = "try")] public static int Try(int length) => Vector128<int>.One.TryCopyTo(s_values.AsSpan(0, length)) ? 1 : 0;
                [UnmanagedCallersOnly(EntryPoint = "relaxed")] public static int Relaxed(int value) => (int)RelaxedSimd.MaxNative(Vector128.Create((float)value), Vector128<float>.One).ToScalar();
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesVectorChecks", Source, optimization);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            ["get", 3], ["get", 4], ["get", -1], ["item", 2], ["item", 4], ["with", 3], ["with", 4], ["create", 1], ["create", 2], ["create", 6],
            ["span", 4], ["span", 3], ["copy", 1], ["copy", 2], ["try", 4], ["try", 3], ["relaxed", 2]).Results;

        Assert.Equal(["3", "trap", "trap", "2", "trap", "7", "trap", "2", "trap", "trap", "1", "trap", "1", "trap", "1", "0", "trap"], results);
    }

    [Theory]
    [InlineData("Vector128.Create((char)input).ToScalar()", "Vector128`1<char>: a vector's elements are integers")]
    [InlineData("Vector128<bool>.Count", "Vector128`1<bool>: a vector's elements are integers")]
    [InlineData("Vector128.Dot(default(Vector128<Plain>), default)", "a vector's elements are integers")]
    public void AVectorOfWhatHasNoLanesIsAnError(string expression, string message)
    {
        var source = $$"""
            using System.Runtime.Intrinsics;
            public struct Plain;
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) { var result = {{expression}}; return 1; }
            }
            """;
        using var assets = TestAssets.Create();

        var failure = Assert.Throws<CompilerException>(() => Compile(assets, "BarebonesNoLanes", source, FinalWasmOptimization.O3));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Contains(message, failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    // Generic code asks before it uses a vector.
    [Fact]
    public void AnyTypeMayBeAskedFor()
    {
        const string Source = """
            using System.Runtime.InteropServices;
            using System.Runtime.Intrinsics;
            public static class Exports
            {
                private static int Lanes<T>() => Vector128<T>.IsSupported ? Vector128<T>.Count : 0;
                [UnmanagedCallersOnly(EntryPoint = "run")] public static int Run(int input) => Lanes<char>() * 100 + Lanes<ushort>() * 10 + Lanes<double>();
            }
            """;
        using var assets = TestAssets.Create();

        Assert.Equal("82", BarebonesModule.Run(Compile(assets, "BarebonesLanes", Source, FinalWasmOptimization.O0), assets.Directory, 0));
        Assert.Equal("82", BarebonesModule.Run(Compile(assets, "BarebonesLanes", Source, FinalWasmOptimization.O3), assets.Directory, 0));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    [InlineData(FinalWasmOptimization.O3, true)]
    public void ALoopOverAnArrayBecomesVectorCode(FinalWasmOptimization optimization, bool vectors)
    {
        const string Source = """
            using System;
            public static class Exports
            {
                private static readonly int[] s_values = new int[64];
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input)
                {
                    int[] values = s_values;
                    for (int index = 0; index < values.Length; index++) values[index] = values[index] * 3 + input;
                    int greatest = 0;
                    for (int index = 0; index < values.Length; index++) greatest = Math.Max(greatest, values[index]);
                    return greatest;
                }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesLoops", Source, optimization);

        Assert.Equal("7", BarebonesModule.Run(compiled, assets.Directory, 7));
        var text = BarebonesModule.Text(compiled, assets.Directory);
        Assert.Equal(vectors, text.Contains("i32x4.add", StringComparison.Ordinal));
        Assert.Equal(vectors, text.Contains("i32x4.max_s", StringComparison.Ordinal));
    }
}

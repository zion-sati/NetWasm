// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A span built over a pointer, as ReadOnlySpan<T>(void*, int) builds a UTF-8 literal's, stores a native int into its
// by-reference field. Once the span's members are inlined its local splits like any other span's, so a method that
// indexes a UTF-8 literal (Pick) or walks one (Sum) keeps no value frame at any optimizing level, nor does one that
// copies one out (Copy) where the inlining policy takes TryCopyTo, as O2, O3 and Oz do. Every result is desktop .NET
// 11's.
public sealed partial class PointerSpanSplitCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pick(int index) => "hello"u8[index % 5] * 3 + "hello"u8.Length;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(int seed)
            {
                var total = seed;
                foreach (var value in "&quot;"u8)
                {
                    total = total * 7 + value;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Copy(Span<byte> destination) => "&lt;"u8.TryCopyTo(destination) ? 4 : -1;

            public static int Run(int input)
            {
                Span<byte> bytes = stackalloc byte[8];
                var result = Pick(input);
                result = result * 31 + Sum(input);
                result = result * 31 + Copy(bytes.Slice(input % 6)) + bytes[2];
                return result;
            }
        }
        """;

    // As .NET 11 computes them.
    public static TheoryData<int, int> Cases => new()
    {
        { 0, 29953777 },
        { 1, 33592239 },
        { 2, 37259469 },
        { 3, 40906550 },
        { 5, 48189251 },
        { 13, 77377848 },
    };

    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void PointerSpanLocalsSplit(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"PointerSpanSplit_{optimization}", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        string[] names = optimization == FinalWasmOptimization.O1 ? ["Pick", "Sum"] : ["Pick", "Sum", "Copy"];
        Assert.Equal(names.ToDictionary(static name => name, static _ => false), Framed(assets, compilation, names));
        foreach (var (input, expected) in Cases.Select(static row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                compilation.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, compilation.StaticDataEnd));
        }
    }

    // Whether each EntryPoint method enters a value frame.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result, string[] names)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(function => names.Any(name => function.Name == "$EntryPoint::" + name))
            .ToDictionary(static function => function.Name["$EntryPoint::".Length..], static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}

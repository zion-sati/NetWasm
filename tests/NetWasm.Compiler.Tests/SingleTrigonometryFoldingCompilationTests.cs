// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// MathF.Sin, Cos and Tan of a float constant are the C library's value at O1 and above: no call is left, and the
// value is the one the runtime's sinf, cosf or tanf returns, as O0's call shows. A constant from 2^28*(pi/2) up in
// magnitude, which the C library reduces with its large-argument method, and an argument known only at run time
// stay calls. Matrix4x4.CreateRotationX of a constant folds too where MathF.SinCos is inlined into it (O3), through
// upstream's RuntimeHelpers.IsKnownConstant branch. The values are pinned from the C library (the oracle libm).
public sealed partial class SingleTrigonometryFoldingCompilationTests
{
    private const string Source = """
        using System;
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static float SinConstant() => MathF.Sin(0.5f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static float CosConstant() => MathF.Cos(100f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static float TanConstant() => MathF.Tan(-1e6f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static float SinNegativeZero() => MathF.Sin(-0f);
            // One float above 3pi/4, above 9pi/4, and the last float below 2^28*(pi/2).
            [MethodImpl(MethodImplOptions.NoInlining)] public static float TanAboveThreeQuarterPi() => MathF.Tan(2.3561945f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static float CosAboveNineQuarterPi() => MathF.Cos(7.0685835f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static float SinLastFolded() => MathF.Sin(4.216574e+8f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static float SinLarge() => MathF.Sin(1e30f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static float SinRuntime(int input) => MathF.Sin(input + 0.25f);
            [MethodImpl(MethodImplOptions.NoInlining)] public static Matrix4x4 RotationX() => Matrix4x4.CreateRotationX(0.5f);

            public static int Run(int input) => input switch
            {
                0 => Bits(SinConstant()),
                1 => Bits(CosConstant()),
                2 => Bits(TanConstant()),
                3 => Bits(SinNegativeZero()),
                4 => Bits(TanAboveThreeQuarterPi()),
                5 => Bits(CosAboveNineQuarterPi()),
                6 => Bits(SinLastFolded()),
                7 => Bits(SinLarge()),
                8 => Bits(SinRuntime(input - 4)),
                9 => Bits(RotationX().M22),
                10 => Bits(RotationX().M23),
                _ => -1,
            };

            private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
        }
        """;

    // Each input's result: the bits the C library's function returns for the argument.
    private static readonly int[] Expected =
    [
        0x3ef57744,                  // sinf(0.5f)
        0x3f5cc0ee,                  // cosf(100f)
        0x3ebf4bb5,                  // tanf(-1e6f)
        unchecked((int)0x80000000),  // sinf(-0f)
        unchecked((int)0xbf800000),  // tanf(2.3561945f)
        0x3f3504f3,                  // cosf(7.0685835f)
        unchecked((int)0xbf7cf804),  // sinf(4.216574e+8f)
        unchecked((int)0xbf4a89b0),  // sinf(1e30f)
        unchecked((int)0xbf651e06),  // sinf(4.25f)
        0x3f60a940,                  // cosf(0.5f), RotationX's M22
        0x3ef57744,                  // sinf(0.5f), RotationX's M23
    ];

    private static readonly string[] Constants =
        ["SinConstant", "CosConstant", "TanConstant", "SinNegativeZero", "TanAboveThreeQuarterPi", "CosAboveNineQuarterPi", "SinLastFolded"];

    private static readonly string[] Calls = ["SinLarge", "SinRuntime"];

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void ConstantsFoldAtO1AndAbove(WasmTarget target, FinalWasmOptimization optimization) =>
        Check(target, optimization, null, folds: optimization != FinalWasmOptimization.O0,
            rotationFolds: optimization == FinalWasmOptimization.O0 ? null : optimization == FinalWasmOptimization.O3);

    // NetWasmManagedConstantMathFolding: Disabled keeps every call at O3 and Oz; Enabled folds MathF's calls at O0.
    // At O0 nothing is inlined, so RotationX calls CreateRotationX, which keeps its own calls, and is not checked.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedConstantMathFolding.Disabled)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz, ManagedConstantMathFolding.Disabled)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0, ManagedConstantMathFolding.Enabled)]
    public void TheOverrideTurnsFoldingOnAndOff(
        WasmTarget target, FinalWasmOptimization optimization, ManagedConstantMathFolding folding) =>
        Check(target, optimization, folding, folds: folding == ManagedConstantMathFolding.Enabled,
            rotationFolds: optimization == FinalWasmOptimization.O0 ? null : false);

    private static void Check(
        WasmTarget target, FinalWasmOptimization optimization, ManagedConstantMathFolding? folding, bool folds, bool? rotationFolds)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"SingleTrigonometryFolding_{target}_{optimization}_{folding}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization,
            OptimizationOverrides: folding is { } value ? new(ConstantMathFolding: value) : null));

        var functions = Functions(Print(assets, result));
        foreach (var name in Constants)
        {
            Assert.Equal(!folds, CallsTrigonometry(functions, name));
        }
        if (rotationFolds is { } folded) Assert.Equal(!folded, CallsTrigonometry(functions, "RotationX"));
        foreach (var name in Calls)
        {
            Assert.True(CallsTrigonometry(functions, name), name);
        }
        for (var input = 0; input < Expected.Length; input++)
        {
            Assert.Equal(Expected[input], ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Whether the EntryPoint method calls a sine, cosine or tangent, managed or the C library's. A folded method that
    // later passes removed (its callers took its constant result) calls none.
    private static bool CallsTrigonometry(Dictionary<string, string> functions, string name) =>
        functions.TryGetValue("EntryPoint::" + name, out var body) && TrigonometryCall().IsMatch(body);

    private static Dictionary<string, string> Functions(string printed) =>
        FunctionHeader().Split(printed).Skip(1)
            .Select(static function => (Name: FunctionName().Match(function), Body: function))
            .Where(static function => function.Name.Success)
            .ToDictionary(static function => function.Name.Groups[1].Value, static function => function.Body, StringComparer.Ordinal);

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"^\$(EntryPoint::[A-Za-z]+) ")]
    private static partial Regex FunctionName();

    // The C library's functions are the runtime's imports.
    [GeneratedRegex(@"call \$(netwasm\.runtime\.v1\.(sinf|cosf|tanf|sincosf)|System\.MathF::(Sin|Cos|Tan|SinCos)|System\.Single::SinCos)\b")]
    private static partial Regex TrigonometryCall();
}

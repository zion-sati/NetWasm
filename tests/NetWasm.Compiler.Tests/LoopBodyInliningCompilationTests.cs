// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A shading helper with a clamp branches, so it is no straight-line leaf. Called
// for every pixel, it still belongs in the pixel loop, as .NET's JIT puts it.
public sealed class LoopBodyInliningCompilationTests
{
    private const string ShadingSource = """
        public sealed class Shader(bool fullBright)
        {
            private readonly bool _fullBright = fullBright;

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            public int Fill(int[] pixels, int light)
            {
                var checksum = 0;
                for (var index = 0; index < pixels.Length; index++)
                {
                    var color = (int)(index * 2654435761u & 0xFFFFFF);
                    pixels[index] = Shade(color, light, index * .75);
                    checksum = checksum * 31 + pixels[index];
                }
                return checksum;
            }

            private int Shade(int color, int light, double distance)
            {
                double factor = _fullBright ? 1 : System.Math.Clamp(light / 255.0 - distance / 2400, .12, 1);
                return (int)((color >> 16 & 255) * factor) << 16 |
                    (int)((color >> 8 & 255) * factor) << 8 | (int)((color & 255) * factor);
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input) =>
                new Shader(false).Fill(new int[640 + input], 96 + input) ^ new Shader(true).Fill(new int[64], input);
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void SpeedBuildsInlineABranchingHelperIntoTheLoopThatCallsIt(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopBodyShading", ShadingSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset == FinalWasmOptimization.O3)
        {
            var fill = Function(assets, result, "Shader::Fill");
            Assert.DoesNotContain("call $Shader::Shade", fill);
            Assert.DoesNotContain("call $System.Math::Clamp", fill);
        }

        // As desktop .NET computes them.
        foreach (var (input, expected) in new[] { (0, -1820115020), (1, 1560962937), (5, 1037969165) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // The comparison is no larger than a leaf and calls a small method, as a sort's calls int.CompareTo. The method that
    // loops is copied for it.
    private const string ComparisonSource = """
        public sealed class Ranking(int[] keys, bool descending)
        {
            private readonly int[] _keys = keys;
            private readonly bool _descending = descending;

            public int Compare(int left, int right)
            {
                var compared = Order(_keys[left], _keys[right]);
                return compared == 0 ? left - right : _descending ? -compared : compared;
            }

            private static int Order(int left, int right) => left < right ? -1 : left > right ? 1 : 0;
        }

        public static class EntryPoint
        {
            private static int First(int[] order, System.Comparison<int> comparison)
            {
                var first = 0;
                for (var index = 1; index < order.Length; index++)
                {
                    if (comparison(order[index], order[first]) < 0) first = index;
                }
                return first;
            }

            public static int Run(int input)
            {
                int[] keys = [5, input, 9, 2, input, 9];
                int[] order = [0, 1, 2, 3, 4, 5];
                return First(order, new Ranking(keys, false).Compare) * 10 + First(order, new Ranking(keys, true).Compare);
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    public void ALoopTakesInTheComparisonItsMethodIsCopiedFor(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopBodyComparison", ComparisonSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        Assert.DoesNotContain("call $Ranking::Compare", Printed(assets, result));
        foreach (var (input, expected) in new[] { (0, 12), (9, 31), (12, 31), (2, 12) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Printed(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    private static string Function(TestAssets assets, CompilationResult result, string name)
    {
        var function = Regex.Match(Printed(assets, result),
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }
}

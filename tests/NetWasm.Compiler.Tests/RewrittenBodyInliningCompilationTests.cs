// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A body a rewrite before inlining changed has no entry stacks until it is validated again, and the inliner needs each
// call's stack to inline a value-type method: a repeated pure call made once (Reused), a pure call moved ahead of its
// loop (Hoisted) and an array sum folded at once (Reduced) leave their struct's Add calls to be inlined in the same
// round, so the struct splits and the three keep no value frame at O3 and Oz. Every result is desktop .NET 11's.
public sealed partial class RewrittenBodyInliningCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private struct Tally
            {
                public int Total;

                public void Add(int value) => Total = Total * 3 + value;
            }

            private struct Sum
            {
                public double Total;

                public void Add(double value) => Total = Total * 0.5 + value;
            }

            // A repeated pure call, which the reuser makes one call before the first round inlines.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Reused(int seed, int n)
            {
                var sum = new Sum();
                for (var i = 0; i < n; i++) sum.Add(Math.Sqrt(seed + i) * Math.Sqrt(seed + i) + i);
                return (int)sum.Total;
            }

            // A pure call of values the loop does not change, which the hoister moves ahead of the loop first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Hoisted(double scale, int n)
            {
                var tally = new Tally();
                for (var i = 0; i < n; i++) tally.Add(i + (int)Math.Sqrt(scale));
                return tally.Total;
            }

            // A loop that sums an array's elements, which the reduction rewrite folds first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Reduced(int[] values, int seed)
            {
                var tally = new Tally { Total = seed };
                var sum = 0;
                for (var i = 0; i < values.Length; i++) sum += values[i];
                tally.Add(sum);
                tally.Add(seed >> 3);
                return tally.Total;
            }

            public static int Run(int input)
            {
                var values = new int[5 + (input & 7)];
                for (var i = 0; i < values.Length; i++) values[i] = input * (i + 1) - i;
                return Reused(input & 0xFFF, 6) * 7 + Hoisted(input & 0xFFFF, 9) * 3 + Reduced(values, input);
            }
        }

        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Builds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm32, FinalWasmOptimization.None },
        { WasmTarget.Wasm64, FinalWasmOptimization.None },
    };

    // Desktop .NET 11.0.0's results.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 14830), (1, 44424), (5, 74704), (77, 265373), (255, 523017), (-3, 7598973), (40000, 8127648)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void StructMethodsInlinedAfterARewriteMatchDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"RewrittenBodyInlining_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset != FinalWasmOptimization.None)
        {
            var framed = Framed(assets, result);
            Assert.True(framed.Count == 3, string.Join(", ", framed.Keys));
            Assert.All(framed, function => Assert.False(function.Value, $"{function.Key} enters a value frame"));
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Whether Reused, Hoisted and Reduced enter a value frame.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(static function => function.Name is "$EntryPoint::Reused" or "$EntryPoint::Hoisted" or "$EntryPoint::Reduced")
            .ToDictionary(static function => function.Name, static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A by-reference local that holds a local's address at every load, as an inlined call's spill of a split field's
// address leaves one (Direct, its address under the next argument's value; Joined, under a conditional argument's join)
// and `ref var alias = ref count` writes one (Alias), is that address (ByReferenceLocalForwarder), so the dereferences
// through it become accesses to the local and the three keep no value frame at O3 and Oz. Joined's conditional argument
// divides in one arm, so it keeps its branch. Every result is desktop .NET 11's.
public sealed partial class ByReferenceHolderCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private struct Pair
            {
                public int X;
                public int Y;
            }

            private static void Add(ref int total, int value) => total += value;

            // A split field's address, which the inlined call spills to a by-reference local.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Direct(int seed, int n)
            {
                var pair = new Pair { X = seed, Y = seed ^ 5 };
                for (var i = 0; i < n; i++)
                {
                    Add(ref pair.X, i * 3);
                    Add(ref pair.Y, pair.X >> 2);
                }
                return pair.X * 31 + pair.Y;
            }

            // The same past a conditional argument's join; the dividing arm keeps the branch.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Joined(int seed, int n)
            {
                var pair = new Pair { X = seed, Y = 3 };
                for (var i = 0; i < n; i++) Add(ref pair.X, (i & 1) != 0 ? seed / (i + 1) : pair.Y + i);
                return pair.X * 17 + pair.Y;
            }

            // An int local's address held by a ref local.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Alias(int seed, int n)
            {
                var count = seed;
                ref var alias = ref count;
                for (var i = 0; i < n; i++) alias = alias * 5 + i;
                return count;
            }

            public static int Run(int input) =>
                Direct(input, 7 + (input & 3)) * 7 + Joined(input, 9) * 3 + Alias(input, 9);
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
        [(0, 137841), (1, 2095945), (5, 9909698), (77, 150559331), (255, 498288834), (-3, -5717818),
            (40000, 829341479)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void SplitFieldsAndLocalsHeldByAReferenceMatchDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ByReferenceHolder_{target}_{preset}", Source);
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

    // Whether Direct, Joined and Alias enter a value frame.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(static function => function.Name is "$EntryPoint::Direct" or "$EntryPoint::Joined" or "$EntryPoint::Alias")
            .ToDictionary(static function => function.Name, static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}

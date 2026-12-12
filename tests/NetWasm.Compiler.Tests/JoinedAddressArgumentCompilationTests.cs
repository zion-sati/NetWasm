// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A local's address passed to an inlined callee under a conditional argument, pushed before the conditional's arms and
// taken by the call at their join, is spilled to a by-reference local. A struct local passed as the receiver of a
// struct method (Tally), as a by-reference argument (Nudge) or by its field's address (Spill) splits, and the
// by-reference local holds its or its field's address (StructLocalScalarReplacer's holder). An int local (Accrue),
// which no split takes out of memory, is read through the address each load of the by-reference local becomes
// (ByReferenceLocalForwarder). So the four keep no value frame at O3 and Oz. One arm of each conditional divides, so it
// keeps its branch: arms that only compute from locals become a select, and no join reaches the call. Every result is
// desktop .NET 11's.
public sealed partial class JoinedAddressArgumentCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private struct Counter
            {
                public int Total;
                public int Count;

                public void Add(int value)
                {
                    Total += value;
                    Count++;
                }
            }

            private struct Pair
            {
                public int X;
                public int Y;
            }

            // The receiver's address is pushed before the argument's arms.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tally(int seed, int n)
            {
                var counter = new Counter();
                for (var i = 0; i < n; i++) counter.Add((i & 1) != 0 ? seed / (i + 1) : -i);
                return counter.Total * 31 + counter.Count;
            }

            private static void Bump(ref Pair pair, int value)
            {
                pair.X += value;
                pair.Y ^= value * 7;
            }

            // A by-reference argument pushed before the next argument's arms.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nudge(int seed, int n)
            {
                var pair = new Pair { X = seed, Y = seed >> 1 };
                for (var i = 0; i < n; i++) Bump(ref pair, i > seed ? i / (seed | 1) : seed ^ i);
                return pair.X * 17 + pair.Y;
            }

            private struct Outer
            {
                public Pair Inner;
                public int Z;
            }

            private static int Grow(ref Pair pair, int value)
            {
                pair.X += value;
                return pair.X ^ pair.Y;
            }

            // A field's address, which the call spills to a by-reference local past the arms' join; the split field is
            // a struct, which the next round splits in turn.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Spill(int seed, int n)
            {
                var outer = new Outer { Inner = new Pair { X = seed * 3, Y = 1 }, Z = seed };
                var sum = 0;
                for (var i = 0; i < n; i++) sum = sum * 31 + Grow(ref outer.Inner, (i & 2) != 0 ? seed / (i | 1) : seed - i);
                return sum + outer.Inner.X * outer.Z;
            }

            private static void Accumulate(ref int total, int value) => total = total * 3 + value;

            // An int local's address, which no struct split takes out of memory: only forwarding its holder does.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Accrue(int seed, int n)
            {
                var total = seed;
                for (var i = 0; i < n; i++) Accumulate(ref total, (i & 1) != 0 ? seed / (i + 2) : i);
                return total;
            }

            public static int Run(int input) =>
                Tally(input, 9 + (input & 7)) * 31 + Nudge(input, 11) * 7 + Spill(input, 6 + (input & 3)) +
                Accrue(input, 8);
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
        [(0, 26709473), (1, 290459067), (5, -2098534033), (77, -2110955575), (255, 1400942787), (-3, -1619261872),
            (40000, 21477377)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void LocalsPassedByAddressUnderAConditionalArgumentMatchDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"JoinedAddressArgument_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset != FinalWasmOptimization.None)
        {
            var framed = Framed(assets, result);
            Assert.True(framed.Count == 4, string.Join(", ", framed.Keys));
            Assert.All(framed, function => Assert.False(function.Value, $"{function.Key} enters a value frame"));
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Whether Tally, Nudge, Spill and Accrue enter a value frame.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(static function => function.Name is "$EntryPoint::Tally" or "$EntryPoint::Nudge" or "$EntryPoint::Spill" or
                "$EntryPoint::Accrue")
            .ToDictionary(static function => function.Name, static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}

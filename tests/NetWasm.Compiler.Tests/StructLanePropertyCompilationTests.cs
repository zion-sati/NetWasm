// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Structs a method builds in a local and returns (set through properties, by a compound assignment, with a call between
// its stores, and one too large for lanes), and a shared dispatch whose declaration has a body, whose struct result the
// caller reads right after the call, so it stays in the call's lanes. Each value is what desktop computes.
public sealed class StructLanePropertyCompilationTests
{
    private const int Implementations = 40;

    [Theory]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    public void PropertiesReadTheLanesTheStructLivesIn(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"StructLaneProperties_{optimization}_{target}", Source());
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(Desktop(3), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, target, result.StaticDataEnd));
    }

    private static string Source()
    {
        var source = new StringBuilder("""
            using System;
            using System.Runtime.CompilerServices;

            public struct Pair
            {
                public int A { get; set; }
                public int B { get; set; }
            }

            public struct Big { public int A, B, C, D, E, F, G; }

            public struct Fields { public int A; public int B; }

            public class MakerBase { public virtual Pair Make(int x) => default; }

            """);
        for (var i = 0; i < Implementations; i++)
        {
            source.AppendLine(CultureInfo.InvariantCulture,
                $"public sealed class M{i} : MakerBase {{ public override Pair Make(int x) => new Pair {{ A = x + {i}, B = {i} }}; }}");
        }
        source.AppendLine(CultureInfo.InvariantCulture, $$"""
            public static class EntryPoint
            {
                // Built in a local and read back through its properties before it returns.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Pair Build(int x)
                {
                    var pair = new Pair();
                    pair.A = x * 2;
                    pair.B = pair.A + 5;
                    return pair;
                }

                // A field read back through the local's address, by a compound assignment.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Fields Compound(int x)
                {
                    var fields = new Fields();
                    fields.A = x;
                    fields.A += 5;
                    fields.B = 2;
                    return fields;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Twice(int x) => x * 2;

                // A call between the stores keeps the struct out of the lanes.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Pair Called(int x)
                {
                    var pair = new Pair();
                    pair.A = x;
                    pair.B = Twice(x);
                    return pair;
                }

                // Too large for lanes: built field by field in the caller's buffer.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Big Large(int x)
                {
                    var big = new Big();
                    big.A = x;
                    big.D = x * 3;
                    big.G = x + 7;
                    return big;
                }

                public static int Run(int input)
                {
                    var built = Build(input);
                    Func<int, Pair> make = Build;
                    var invoked = make(input + 1);
                    var total = built.A + built.B * 10 + invoked.A * 100 + invoked.B * 1000;
                    var compound = Compound(input);
                    var called = Called(input);
                    total += (compound.A + compound.B + called.A + called.B) * 1000000;
                    var large = Large(input);
                    total += (large.A + large.D + large.G) * 10000;
                    MakerBase[] makers = [{{string.Join(", ", Enumerable.Range(0, Implementations).Select(i => $"new M{i}()"))}}];
                    foreach (var maker in makers)
                    {
                        var made = maker.Make(input);
                        total += made.A - made.B;
                    }
                    return total;
                }
            }
            """);
        return source.ToString();
    }

    private static int Desktop(int input)
    {
        static (int A, int B) Build(int x) => (x * 2, x * 2 + 5);
        var built = Build(input);
        var invoked = Build(input + 1);
        return built.A + built.B * 10 + invoked.A * 100 + invoked.B * 1000 + (input + input * 3 + input + 7) * 10000 +
            (input + 5 + 2 + input + input * 2) * 1000000 + Implementations * input;
    }
}

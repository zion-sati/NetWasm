// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A System.Numerics vector's lane stored with a conditional value whose one arm divides, so the variable's address is
// pushed before the arms and taken by the store at their join: a direct lane store (Lane), C#'s `v.Y += a` (Compound), a
// store to a vector argument (Argument), both kinds in one body (Twice) and a deconstruction's last target
// (Deconstruct); and a lane address held in a by-reference local: a `ref` local (Holder), C#'s spill of a compound
// assignment's address across a switch expression (Switch) and of a deconstruction's first target (DeconstructFirst).
// Every result is desktop .NET 11's.
public sealed partial class VectorLaneJoinCompilationTests
{
    private const string Source = """
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            // A lane store whose value is a conditional with a dividing arm, so the variable's address is pushed before the
            // arms and taken by the store at their join.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                for (var i = 0; i < n; i++)
                {
                    v.X = (i & 1) != 0 ? seed / (i + 1) : v.Y + i;
                    v.Y = v.Y * 0.5f + v.X;
                }
                return (int)(v.X * 3 + v.Y + v.Z);
            }

            // C#'s `v.Y += a`, through a dup of the lane's address and a read through it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Compound(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++) v.Y += (i & 2) != 0 ? seed / (i | 1) : v.X - i;
                return (int)(v.X + v.Y * 7);
            }

            // A lane store of a vector passed by value, through the argument's address.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Argument(Vector3 v, int seed, int n)
            {
                for (var i = 0; i < n; i++)
                {
                    v.Z = (i & 1) != 0 ? seed / (i + 1) : v.Y + i;
                    v.Y = v.Y * 0.5f + v.Z;
                }
                return (int)(v.X + v.Y * 3 + v.Z);
            }

            // Two lane stores past joins in one body, a direct one and C#'s `v.W += a`.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(int seed, int n)
            {
                var v = new Vector4(seed, 1, 2, 3);
                for (var i = 0; i < n; i++)
                {
                    v.X = (i & 1) != 0 ? seed / (i + 1) : v.W + i;
                    v.W += (i & 2) != 0 ? seed / (i | 1) : v.X - i;
                }
                return (int)(v.X * 3 + v.W + v.Y + v.Z);
            }

            // A deconstruction's last target, whose lane address stays on the stack across the join.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Deconstruct(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                var t = 0f;
                for (var i = 0; i < n; i++)
                {
                    (t, v.Y) = (v.X + t, (i & 1) != 0 ? seed / (i + 1) : v.Y + i);
                    v.X = v.X * 0.5f + v.Y;
                }
                return (int)(v.X + v.Y * 3 + t);
            }

            // A lane's address held in a by-reference local and stored through with a conditional value.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Holder(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                ref var x = ref v.X;
                for (var i = 0; i < n; i++)
                {
                    x = (i & 1) != 0 ? seed / (i + 1) : x * 0.5f + v.Y + i;
                    v.Y = v.Y * 0.5f + x;
                }
                return (int)(v.X * 3 + v.Y + v.Z);
            }

            // C#'s `v.Y += a` with a switch expression's value, whose lane address C# holds in a by-reference local across the arms.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Switch(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++) v.Y += (i & 3) switch { 0 => seed / (i | 1), 1 => v.X, _ => -i };
                return (int)(v.X + v.Y * 7);
            }

            // A deconstruction's first target, which C# holds in a by-reference local, and its last, on the stack.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DeconstructFirst(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                for (var i = 0; i < n; i++)
                {
                    (v.Z, v.Y) = (v.X + v.Z * 0.5f, (i & 1) != 0 ? seed / (i + 1) : v.Y + i);
                    v.X = v.X * 0.5f + v.Y;
                }
                return (int)(v.X + v.Y * 3 + v.Z);
            }

            public static int Run(int input) =>
                Lane(input & 0xFFFF, 9) * 5 + Compound(input & 0xFFF, 7) +
                Argument(new Vector3(input & 0xFF, 2, 3), input & 0xFFFF, 7) * 3 + Twice(input & 0xFFF, 8) +
                Deconstruct(input & 0xFFF, 8) + Holder(input & 0xFFFF, 9) * 7 + Switch(input & 0xFFF, 9) +
                DeconstructFirst(input & 0xFFF, 8) * 11;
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
        [(0, 844), (1, 900), (5, 1338), (77, 11574), (255, 36875), (-3, 3830481), (40000, 2393092)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void VectorLanesStoredPastAJoinMatchDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"VectorLaneJoin_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset != FinalWasmOptimization.None)
        {
            var framed = Framed(assets, result);
            Assert.True(framed.Count == 8, string.Join(", ", framed.Keys));
            Assert.All(framed, function => Assert.False(function.Value, $"{function.Key} enters a value frame"));
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Whether each of the eight methods enters a value frame.
    private static Dictionary<string, bool> Framed(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, $"application-{Guid.NewGuid():N}.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionHeader().Split(printed.StandardOutput).Skip(1)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .Where(static function => function.Name is "$EntryPoint::Lane" or "$EntryPoint::Compound" or "$EntryPoint::Argument" or
                "$EntryPoint::Twice" or "$EntryPoint::Deconstruct" or "$EntryPoint::Holder" or "$EntryPoint::Switch" or
                "$EntryPoint::DeconstructFirst")
            .ToDictionary(static function => function.Name, static function => FrameEnter().IsMatch(function.Body));
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionHeader();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FrameEnter();
}

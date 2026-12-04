// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class SpeedInliningCompilationTests
{
    private const string Source = """
        using System;
        public sealed class Counter
        {
            private int _count;
            public int Count => _count;
            public void Add(int value) => _count += value;
            // Larger than the 16 IL bytes the JIT always inlines.
            public int Twice() => _count * 2 + _count / 3 + _count % 5;
            public int Answer() => 42;
        }
        public static class EntryPoint
        {
            private static int Next(int value) => value + 1;
            private static int Square(int value) => Next(value) * Next(value);
            private static int Half(int value) => value / 2;
            public static int Run(int input)
            {
                var counter = new Counter();
                var total = 0;
                try
                {
                    for (var index = 0; index < input; index++)
                    {
                        counter.Add(Next(index));
                        total += Square(index);
                    }
                }
                finally
                {
                    total += counter.Count;
                }
                total += Half(input);
                var missing = input > 100 ? counter : null;
                // The receiver's null check still precedes each inlined body.
                try { total += missing!.Twice(); } catch (NullReferenceException) { total += 1000; }
                try { total += missing!.Answer(); } catch (NullReferenceException) { total += 2000; }
                return total;
            }
        }
        """;

    [Theory]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void InlinesSmallCalleesAtO3AndInsideLoopsAtOzAndKeepsTheirSemantics(bool optimize, WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("SpeedInlining", Source) : assets.CompileSource("SpeedInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));
        var methods = result.Program.Methods.Values
            .Select(body => $"{body.Method.DeclaringType.FullName}::{body.Method.Definition.Name}")
            .ToHashSet();

        // Next is reached only through Square, so a nested round removes it too. Oz inlines the calls inside
        // the loop, and field accessors and callees of at most 16 IL bytes anywhere, so Count (in the finally) and
        // Half (after the loop) go; Twice (after the loop, larger) stays a call.
        string[] inlined =
            ["EntryPoint::Next", "EntryPoint::Square", "EntryPoint::Half", "Counter::Add", "Counter::get_Count", "Counter::Twice"];
        string[] remaining = preset switch
        {
            FinalWasmOptimization.O3 => [],
            FinalWasmOptimization.Oz => ["Counter::Twice"],
            _ => inlined,
        };
        Assert.Equal(remaining, inlined.Where(methods.Contains));
        // Answer never touches its receiver, so a virtual call to it keeps its null check.
        Assert.Contains("Counter::Answer", methods);
        // 1^2 + ... + 5^2 = 55, Count = 1 + ... + 5 = 15, Half = 2.
        Assert.Equal(3072, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 5, target, result.StaticDataEnd));
        Assert.Equal(3000, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, target, result.StaticDataEnd));
    }

    private const string ValueSource = """
        using System;
        public struct Pair
        {
            public int Left;
            public int Right;
            public Pair(int left, int right) { Left = left; Right = right; }
            public int Sum => Left + Right;
            public void Swap() => (Left, Right) = (Right, Left);
            public Pair Doubled() => new(Left * 2, Right * 2);
        }
        public static class Counts<T>
        {
            public static int Next(T[] values) => values.Length + 1;
        }
        public static class EntryPoint
        {
            private static bool StartsWith(ReadOnlySpan<int> span, int value) => !span.IsEmpty && span[0] == value;
            private static int At(ReadOnlySpan<int> span, int index) => span[index];
            private static T Last<T>(T[] values, T fallback) => values.Length == 0 ? fallback : values[values.Length - 1];
            public static int Run(int input)
            {
                var pair = new Pair(input, 3);
                pair.Swap();
                var doubled = pair.Doubled();
                var values = new int[input];
                for (var index = 0; index < values.Length; index++) values[index] = index * 7;
                var total = pair.Sum * 100 + doubled.Left * 10 + doubled.Right + Counts<int>.Next(values) + Last(values, -1);
                total += StartsWith(values, 0) ? 1000 : 2000;
                total += (int)((input + 7.25m) / (input + 1.5m) * 100m);
                // The span indexer throws from its inlined body.
                try { total += At(values, input); } catch (IndexOutOfRangeException) { total += 5000; }
                return total;
            }
        }
        """;

    [Theory]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(false, WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(false, WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(true, WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(true, WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void InlinesValueTypeMembersConstructorsAndGenericInstantiations(bool optimize, WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("ValueInlining", ValueSource) : assets.CompileSource("ValueInlining", ValueSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));
        // Instantiations are kept apart, and their names carry the assembly and type arguments.
        var methods = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values).Select(Name).ToHashSet();

        string[] inlined = ["Pair::get_Sum", "Pair::Swap", "Pair::.ctor", "Counts`1::Next", "EntryPoint::Last"];
        Assert.Equal(preset == FinalWasmOptimization.O3 ? [] : inlined, inlined.Where(methods.Contains));
        foreach (var input in new[] { 0, 4 })
        {
            Assert.Equal(Expected(input), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Guid.Equals(Guid) => EqualsCore(this, g): a wrapper within the JIT's 16 IL bytes of a callee asking to be inlined
    // that is past the composed budget. Called in a loop, O3 takes it as O2 and Oz do (by the always-inline rule), so
    // no call to it, nor the value frame its call entered for the argument's address, is left in the loop.
    private const string WrapperSource = """
        using System.Runtime.CompilerServices;
        public struct Wide
        {
            public int A, B, C, D, E, F, G, H, I, J, K, L;
            public Wide(int seed, int last) { A = seed; B = seed + 1; C = seed + 2; D = seed + 3; E = seed + 4; F = seed + 5; G = seed + 6; H = seed + 7; I = seed + 8; J = seed + 9; K = seed + 10; L = last; }
            public bool Equals(Wide other) => EqualsCore(this, other);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static bool EqualsCore(in Wide left, in Wide right) =>
                left.A == right.A && left.B == right.B && left.C == right.C && left.D == right.D &&
                left.E == right.E && left.F == right.F && left.G == right.G && left.H == right.H &&
                left.I == right.I && left.J == right.J && left.K == right.K && left.L == right.L;
        }
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var a = new Wide(input, 1);
                var b = new Wide(input, 2);
                var equal = 0;
                for (var index = 0; index < input; index++)
                {
                    if (((index & 1) == 0 ? a : b).Equals(a)) equal++;
                }
                return equal * 10 + input;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    public void ALoopTakesAnAlwaysSizedWrapperOfALargeCalleeAskingToBeInlined(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(new CompilerOptions(assets.CompileOptimizedSource("WrapperInlining", WrapperSource),
            [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: preset));
        var methods = result.Program.Methods.Values.Select(Name).ToHashSet();

        // O1 takes only what a callee asks for, so the wrapper stays a call there, with EqualsCore inlined into it.
        string[] inlined = ["Wide::Equals", "Wide::EqualsCore"];
        string[] remaining = preset switch
        {
            FinalWasmOptimization.None => inlined,
            FinalWasmOptimization.O1 => ["Wide::Equals"],
            _ => [],
        };
        Assert.Equal(remaining, inlined.Where(methods.Contains));
        foreach (var input in new[] { 0, 5, 8 })
        {
            Assert.Equal((input + 1) / 2 * 10 + input,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Name(ManagedMethodBody body)
    {
        var type = body.Method.DeclaringType.FullName ?? body.Method.DeclaringType.CanonicalName;
        return $"{type[(type.IndexOf(']') + 1)..].Split('<')[0]}::{body.Method.Definition.Name}";
    }

    private static int Expected(int input)
    {
        var (left, right) = (3, input);
        var total = (left + right) * 100 + left * 2 * 10 + right * 2 + input + 1 + (input == 0 ? -1 : (input - 1) * 7);
        total += input > 0 ? 1000 : 2000;
        total += (int)((input + 7.25m) / (input + 1.5m) * 100m);
        return total + 5000;
    }
}

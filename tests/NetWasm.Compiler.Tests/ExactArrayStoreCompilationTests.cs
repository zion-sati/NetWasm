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

// A store into an array whose static element type is its actual one, a parameter or static field of string[] or of a
// sealed class's array, skips the covariant store check at every level that eliminates it, while a store into an array of
// an open class or of object keeps it and throws ArrayTypeMismatchException as desktop .NET does when the array holds a
// more derived element type. A program whose every reference store is exact, an object[] initializer's every element
// included, reaches no ArrayTypeMismatchException.
public sealed class ExactArrayStoreCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class Leaf
        {
            public readonly int Value;
            public Leaf(int value) => Value = value;
        }

        public class Node
        {
            public int Value;
        }

        public sealed class Branch : Node
        {
        }

        public static class EntryPoint
        {
            private static readonly string[] s_names = new string[4];
            private static readonly Leaf[] s_leaves = new Leaf[4];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreName(string[] names, int index, string value) => names[index] = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreLeaf(Leaf[] leaves, int index, Leaf value) => leaves[index] = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void FillLeaves(int input)
            {
                for (var i = 0; i < 4; i++) s_leaves[i] = new Leaf(input + i);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreNode(Node[] nodes, int index, Node value) => nodes[index] = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreObject(object[] items, int index, object value) => items[index] = value;

            public static int Run(int input)
            {
                var slot = input & 3;
                for (var i = 0; i < 4; i++) StoreName(s_names, i, i == slot ? "abc" : "de");
                FillLeaves(input);
                StoreLeaf(s_leaves, slot, new Leaf(input * 7));
                var total = 0;
                for (var i = 0; i < 4; i++) total += s_names[i].Length * (i + 1) + s_leaves[i].Value;
                Node[] nodes = (input & 1) == 0 ? new Branch[2] : new Node[2];
                try { StoreNode(nodes, 0, new Node { Value = input }); total += 10_000; }
                catch (ArrayTypeMismatchException) { total += 20_000; }
                object[] items = (input & 2) == 0 ? new string[2] : new object[2];
                try { StoreObject(items, 1, input); total += 100_000; }
                catch (ArrayTypeMismatchException) { total += 200_000; }
                return total;
            }
        }
        """;

    private const string ExactOnlySource = """
        using System.Runtime.CompilerServices;

        public sealed class Leaf
        {
            public readonly int Value;
            public Leaf(int value) => Value = value;
        }

        public static class EntryPoint
        {
            private static readonly string[] s_names = new string[4];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreName(string[] names, int index, string value) => names[index] = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(object[] parts) => ((string)parts[1]).Length + ((Leaf)parts[0]).Value;

            public static int Run(int input)
            {
                var leaves = new Leaf[2];
                leaves[input & 1] = new Leaf(input);
                StoreName(s_names, input & 3, "abc");
                // An initializer stores every element into the array newarr made, through a copy of it.
                return Sum(new object[] { leaves[input & 1], s_names[input & 3], input });
            }
        }
        """;

    // As desktop .NET computes them.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 220027), (1, 210037), (2, 120047), (3, 110057), (6, 120087), (41, 210437)];

    private static readonly string[] Exact = ["StoreName", "StoreLeaf", "FillLeaves"];
    private static readonly string[] Checked = ["StoreNode", "StoreObject"];

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AStoreIntoAnArrayOfItsExactElementTypeIsNotChecked(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, $"ExactArrayStore_{target}_{optimization}", Source, target, optimization);

        var printed = Print(assets, result);
        foreach (var name in Exact)
        {
            // O0 eliminates no store check.
            Assert.True(optimization == FinalWasmOptimization.O0 == ChecksTheStore(printed, name), name);
        }
        foreach (var name in Checked)
        {
            Assert.True(ChecksTheStore(printed, name), name);
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0, true)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    public void OnlyExactStoresReachNoArrayTypeMismatchException(FinalWasmOptimization optimization, bool reached)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, $"ExactStoresOnly_{optimization}", ExactOnlySource, WasmTarget.Wasm32, optimization);

        var types = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.DeclaringType.FullName)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(reached, types.Contains("System.ArrayTypeMismatchException"));
        Assert.Equal(3, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd));
        Assert.Equal(8, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    private static CompilationResult Compile(TestAssets assets, string name, string source, WasmTarget target,
        FinalWasmOptimization optimization) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assets.CompileOptimizedSource(name, source), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: optimization));

    // The covariant check asks the runtime whether the value's type is assignable to the array's element type.
    private static bool ChecksTheStore(string printed, string name) =>
        Function(printed, $"EntryPoint::{name}").Contains(RuntimeAbi.RuntimeIsAssignable, StringComparison.Ordinal);

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    private static string Function(string printed, string name)
    {
        var function = Regex.Match(printed,
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }
}

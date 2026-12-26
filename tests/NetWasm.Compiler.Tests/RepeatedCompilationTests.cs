// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Reflection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Runs alone: another test's compile would add its own types to the tables it reads.
[CollectionDefinition(nameof(StaticTables), DisableParallelization = true)]
public sealed class StaticTables;

// A compile server, a hot reload session and a test host compile for hours in one process. What the compiler keeps for the life of
// the process must not grow with each compile of the same program.
[Collection(nameof(StaticTables))]
public sealed class RepeatedCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    public void CompilingAProgramAgainAddsNothingToTheStaticTables(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var app = assets.CompileUnsafeSource("Repeated", """
            using System.Collections.Generic;
            public enum Color : byte { Red, Green }
            public struct Pair<TFirst, TSecond> { public TFirst First; public TSecond Second; }
            public static class Entry
            {
                private static T[] Twice<T>(T value) => new List<T> { value, value }.ToArray();
                private static int Next(int value) => value + 1;
                public static unsafe int Run(int input)
                {
                    var steps = new Dictionary<int, delegate*<int, int>[]> { [input] = [&Next] };
                    input = steps[input][0](input);
                    var pairs = new Dictionary<Color, Pair<int[], Color>> { [Color.Green] = new() { First = Twice(input), Second = Color.Green } };
                    return pairs[Color.Green].First.Length + (int)pairs[Color.Green].Second;
                }
            }
            """);
        var options = new CompilerOptions(app, [assets.CoreLib], "Entry", "Run", [], WasmTarget.Wasm32, Optimization: optimization);
        NetWasmCompiler.Compile(options);
        NetWasmCompiler.Compile(options);
        var second = Sizes();

        NetWasmCompiler.Compile(options);

        Assert.Contains(second, static table => table.Key.EndsWith("CliTypeIdentity.s_instantiations", StringComparison.Ordinal) && table.Value > 0);
        var grown = Sizes().Where(table => table.Value != second.GetValueOrDefault(table.Key))
            .Select(table => $"{table.Key}: {second.GetValueOrDefault(table.Key)} to {table.Value}").ToArray();
        Assert.True(grown.Length == 0, "Another compile of the program changed: " + string.Join(", ", grown));
    }

    // The number of entries in every collection a static field of the compiler holds.
    private static SortedDictionary<string, int> Sizes()
    {
        var sizes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var assembly in Assemblies())
            foreach (var type in assembly.GetTypes().Where(static type => !type.ContainsGenericParameters))
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (typeof(ICollection).IsAssignableFrom(field.FieldType) && field.GetValue(null) is ICollection table)
                        sizes[$"{type.FullName}.{field.Name}"] = table.Count;
        return sizes;
    }

    // The compiler's own assemblies, from the ones its host project reaches.
    private static HashSet<Assembly> Assemblies()
    {
        var found = new HashSet<Assembly>();
        var pending = new Stack<Assembly>([typeof(INetWasmCompiler).Assembly]);
        while (pending.TryPop(out var assembly))
            if (found.Add(assembly))
                foreach (var reference in assembly.GetReferencedAssemblies())
                    if (reference.Name!.StartsWith("NetWasm.Compiler", StringComparison.Ordinal)) pending.Push(Assembly.Load(reference));
        return found;
    }
}

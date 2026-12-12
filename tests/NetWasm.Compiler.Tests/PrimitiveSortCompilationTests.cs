// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A primitive key sorted with the default comparer takes CoreLib's direct-comparison sort (GenericArraySortHelper), as
// CoreCLR's does, and never calls a Comparison<T> delegate per comparison; a comparer that is not the default one keeps
// the delegate sort. A program that sorts primitives only without a comparer, alone or with items, keeps no comparer
// sort at all. Correctness against desktop .NET is ArraySortCompatibilityCorpusTests'.
public sealed class PrimitiveSortCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public static class Sorts
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Default(int[] values)
            {
                Array.Sort(values);
                var keys = new int[values.Length];
                var items = new long[values.Length];
                for (var index = 0; index < keys.Length; index++)
                {
                    keys[index] = values[index] % 97;
                    items[index] = index;
                }
                Array.Sort(keys, items);
                var hash = values[0] * 31 + values[values.Length - 1];
                for (var index = 0; index < keys.Length; index++)
                {
                    hash = hash * 31 + keys[index];
                }
                keys.AsSpan().Sort(items.AsSpan());
                return hash * 31 + (int)items[0];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Descending(int[] values)
            {
                Array.Sort(values, Comparer<int>.Create(static (left, right) => right.CompareTo(left)));
                return values[0] * 31 + values[values.Length - 1];
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new int[100 + input];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = (index * 7919) % 1009 - 500;
                }
                return input == 0 ? Sorts.Default(values) : Sorts.Descending(values);
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void APrimitiveSortedWithTheDefaultComparerComparesDirectly(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var defaultOnly = Compile(assets, "Default", preset);
        var printed = Print(assets, defaultOnly);
        Assert.Contains("GenericArraySortHelper", printed);
        Assert.DoesNotMatch(@"\(func \$[^\n]*delegate\.invoke<[^\n]*Comparison", printed);
        // The comparer sorts are reached only through ArraySortHelper's Default instance, which its static constructor
        // makes: neither the single sort's nor the sort with items is left.
        Assert.DoesNotMatch(@"\(func \$[^\n]*static\.initialize<[^\n]*\.ArraySortHelper`[12]<", printed);

        // As desktop .NET computes them: a hash of the sorted values and keys and the first item, then the values descending.
        Assert.Equal(313091085,
            ExecuteWithStandardWasiNode(defaultOnly.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32,
                defaultOnly.StaticDataEnd));
        var both = Compile(assets, "Both", preset);
        Assert.Equal(15155,
            ExecuteWithStandardWasiNode(both.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
                both.StaticDataEnd));
    }

    private static CompilationResult Compile(TestAssets assets, string name, FinalWasmOptimization preset)
    {
        // The default-only program never reaches the comparer sort, so its module holds only the direct one.
        var source = name == "Default"
            ? Source.Replace("input == 0 ? Sorts.Default(values) : Sorts.Descending(values)", "Sorts.Default(values)")
            : Source;
        var assembly = assets.CompileOptimizedSource("PrimitiveSort" + name, source);
        return NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: preset));
    }

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }
}

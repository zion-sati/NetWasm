// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A loop that holds the same reference across an allocating call on every pass writes it to its root slot once, before the
// loop. Nothing else in these loops stores to memory, so a store in one is a root written again on each pass.
public sealed class LoopRootCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class Item(int value) { public int Value { get; } = value; }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Allocate(int value) => new Item(value).Value + new int[value + 1].Length;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Held(Item item, int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++) sum += Allocate(i) + item.Value;
                return sum + item.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Written(Item item, int count)
            {
                var sum = Allocate(count);
                for (var i = 0; i < count; i++) sum += Allocate(i) + item.Value;
                return sum + item.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Assigned(Item item, int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++)
                {
                    sum += Allocate(i) + item.Value;
                    if (sum > 20) item = Next(item);
                }
                return sum + item.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Item Next(Item item) => new(item.Value + 1);

            public static int Run(int input) => Held(new Item(input), 6) + Written(new Item(input), 6) + Assigned(new Item(input), 6);
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AReferenceTheLoopNeverAssignsIsWrittenBeforeItAlone(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"LoopRoots_{optimization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: optimization));
        var module = Path.Combine(assets.Directory, "compiled.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);

        var held = LoopsOf(printed.StandardOutput, "Held");
        Assert.Contains(held, static loop => loop.Contains("call $EntryPoint::Allocate", StringComparison.Ordinal));
        Assert.All(held, static loop => Assert.DoesNotContain("i32.store", loop, StringComparison.Ordinal));
        // The call before the loop has written the slot: nothing writes it again.
        Assert.Equal(Stores(printed.StandardOutput, "Held"), Stores(printed.StandardOutput, "Written"));
        Assert.All(LoopsOf(printed.StandardOutput, "Written"), static loop => Assert.DoesNotContain("i32.store", loop, StringComparison.Ordinal));
        Assert.Contains(LoopsOf(printed.StandardOutput, "Assigned"), static loop => loop.Contains("i32.store", StringComparison.Ordinal));
    }

    // Each loop of the method, from its line to the end indented as it is.
    private static string[] LoopsOf(string module, string method)
    {
        var lines = LinesOf(module, method);
        return [.. lines.Index().Where(static line => line.Item.TrimStart().StartsWith("loop", StringComparison.Ordinal))
            .Select(line => string.Join('\n', lines.Skip(line.Index).TakeWhile(end => end != Indent(line.Item) + "end")))];
    }

    private static int Stores(string module, string method) =>
        LinesOf(module, method).Count(static line => line.Contains("i32.store", StringComparison.Ordinal));

    private static string[] LinesOf(string module, string method) =>
        [.. module.Split('\n').SkipWhile(line => !line.StartsWith($"  (func $EntryPoint::{method} ", StringComparison.Ordinal)).Skip(1)
            .TakeWhile(static line => !line.StartsWith("  (", StringComparison.Ordinal))];

    private static string Indent(string line) => line[..^line.TrimStart().Length];
}

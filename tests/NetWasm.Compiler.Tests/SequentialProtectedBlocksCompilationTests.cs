// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Protected blocks in a row whose continuations reach code past the next one: a using block whose goto leads to shared
// code (O1 and above copy the finally, and the copy jumps there), and at every level a catch whose goto leads to code
// that jumps to a shared exit. Each block's continuation dispatcher held the code to the method's end, the later blocks
// and their own dispatchers with it, so each block doubled the method: ten using blocks with a return gave 1,024 copies
// of the last one (before a copy that goes to a return ended in it), and a hash fixture compiled to a 31 MB function.
// Using blocks, locks and foreach loops with a return in them, and void returns, run alongside. Twice the blocks
// must now make each method's function less than four times the size (a dispatcher's exits each test the counter
// against its blocks, exits times blocks until they share one test, so the code grows by at most the square of the
// blocks; doubling 6 blocks to 12 made them 64 times the size), and every method answers as on desktop.
public sealed class SequentialProtectedBlocksCompilationTests
{
    private const int Blocks = 6;

    private static readonly string[] Methods =
        ["Usings", "UsingGotos", "Locks", "Foreach", "Gotos", "NestedUsings", "Exits"];

    public static TheoryData<bool, FinalWasmOptimization> Cases()
    {
        var cases = new TheoryData<bool, FinalWasmOptimization>();
        foreach (var optimization in new[] { FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.Oz })
        {
            cases.Add(false, optimization);
            cases.Add(true, optimization);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EachProtectedBlockAddsItsCodeOnce(bool optimize, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var name = $"SequentialProtectedBlocks{optimization}{(optimize ? "Release" : "Debug")}";
        var small = Compile(assets, name + "Small", Source(Blocks), optimize, optimization);
        var large = Compile(assets, name + "Large", Source(2 * Blocks), optimize, optimization);

        var smallSizes = WasmFunctionSizes.Of(small.ApplicationModule);
        var largeSizes = WasmFunctionSizes.Of(large.ApplicationModule);
        foreach (var method in Methods)
        {
            var before = smallSizes[$"EntryPoint::{method}"];
            var after = largeSizes[$"EntryPoint::{method}"];
            Assert.True(after < before * 4,
                $"{method}: {before} bytes with {Blocks} blocks, {after} with {2 * Blocks}.");
        }
        var expected = Assert.Single(InProcessDesktopResults.Of(Source(2 * Blocks), name + "Desktop"));
        Assert.Equal(expected, ExecuteWithStandardWasiNode(
            large.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, large.StaticDataEnd));
    }

    private static CompilationResult Compile(
        TestAssets assets, string name, string source, bool optimize, FinalWasmOptimization optimization)
    {
        var assembly = optimize ? assets.CompileOptimizedSource(name, source) : assets.CompileSource(name, source);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        return services.GetRequiredService<INetWasmCompiler>().Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization));
    }

    // Each method has `blocks` protected blocks in a row; an input of 100 + k leaves through block k.
    private static string Source(int blocks)
    {
        var usings = new StringBuilder();
        var usingGotos = new StringBuilder();
        var locks = new StringBuilder();
        var foreachs = new StringBuilder();
        var gotos = new StringBuilder();
        var nested = new StringBuilder();
        var exits = new StringBuilder();
        for (var k = 0; k < blocks; k++)
        {
            usings.AppendLine(CultureInfo.InvariantCulture, $"        using (var r{k} = new Resource(x + {k})) if (x == {100 + k}) return {k + 1};");
            usingGotos.AppendLine(CultureInfo.InvariantCulture,
                $"        using (var r{k} = new Resource(x + {k})) {{ if (x == {100 + k}) goto Shared; total += r{k}.Value; }}");
            locks.AppendLine(CultureInfo.InvariantCulture, $"        lock (Gate) {{ if (x == {100 + k}) return {k + 1}; s_sum += Work(x + {k}); }}");
            foreachs.AppendLine(CultureInfo.InvariantCulture,
                $"        foreach (var v{k} in Items(x)) {{ if (v{k} == {100 + k}) return {k + 1}; s_sum += v{k} * {k + 1}; }}");
            gotos.AppendLine(CultureInfo.InvariantCulture, $$"""
                        try { if (x == {{100 + k}}) goto Early{{k}}; total += Work({{k}}); }
                        catch (InvalidOperationException) { total -= {{k}}; }
                        total += 2;
                        goto Next{{k}};
                    Early{{k}}:
                        if (total > {{k}}) total -= Work({{500 + k}});
                        goto Done;
                    Next{{k}}:
                """);
            exits.AppendLine(CultureInfo.InvariantCulture,
                $"        using (var r{k} = new Resource(x + {k})) {{ if (x == {100 + k}) return; s_sum += r{k}.Value; }}");
        }
        for (var k = 0; k < blocks; k += 2)
        {
            nested.AppendLine(CultureInfo.InvariantCulture, $$"""
                        using (var a{{k}} = new Resource(x + {{k}}))
                        {
                            using (var b{{k}} = new Resource(x + {{k + 1}})) { if (x == {{100 + k}}) return {{k + 1}}; }
                            if (x == {{101 + k}}) return {{k + 2}};
                        }
                """);
        }
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;

            public sealed class Resource : IDisposable
            {
                public static int Disposed;
                public readonly int Value;
                public Resource(int value) { Value = value; }
                public void Dispose() => Disposed = unchecked(Disposed * 3 + Value);
            }

            public static class EntryPoint
            {
                private static readonly object Gate = new();
                private static int s_sum;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Work(int x) => x == int.MinValue ? throw new InvalidOperationException() : x;

                private static IEnumerable<int> Items(int x)
                {
                    yield return x;
                    yield return x + 1;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Usings(int x)
                {
            {{usings}}
                    return 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int UsingGotos(int x)
                {
                    var total = x;
            {{usingGotos}}
                    return total;
                Shared:
                    total = Work(total) * 5;
                    return total + 1;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Locks(int x)
                {
            {{locks}}
                    return 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Foreach(int x)
                {
            {{foreachs}}
                    return 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Gotos(int x)
                {
                    var total = x;
            {{gotos}}
                    return total;
                Done:
                    return -total * 3;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int NestedUsings(int x)
                {
            {{nested}}
                    return 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Exits(int x)
                {
            {{exits}}
                }

                public static int Run(int input)
                {
                    var total = input;
                    foreach (var x in new[] { 0, 1, 99, 100, 101, 103, 104, 105, 107, 110, 111, 112 })
                    {
                        total = unchecked(total * 31 + Usings(x));
                        total = unchecked(total * 31 + UsingGotos(x));
                        total = unchecked(total * 31 + Locks(x));
                        total = unchecked(total * 31 + Foreach(x));
                        total = unchecked(total * 31 + Gotos(x));
                        total = unchecked(total * 31 + NestedUsings(x));
                        Exits(x);
                    }
                    return unchecked(total * 31 + s_sum * 7 + Resource.Disposed);
                }

                public static int[] Results() => new[] { Run(0) };
            }
            """;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// Every access to a rectangular array reads the lower bounds only when the program makes an array that has some. An edit that
// brings the first such array, or takes the last one away, changes the code of methods it does not touch.
public sealed class BoundedArrayUnitTests
{
    private const string None = "2";
    private const string Created = "((int[,])Array.CreateInstance(typeof(int), new[] { 2, 3 }, new[] { 1, 1 }))[1, 1] + 3";
    private const string Constructed = "Make(1, 2, 1, 3)[2, 2] + 4";

    private static string Program(string made, string read = "grid[1, 2]") => $$"""
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            public static int Run(int input) => Reads(new int[2, 3], input) + Makes();

            private static int Reads(int[,] grid, int value)
            {
                grid[1, 2] = value;
                return {{read}};
            }

            private static int Makes() => {{made}};

            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            private static extern int[,] Make(int lower, int length, int nextLower, int nextLength);
        }
        """;

    [Theory]
    [InlineData(Created, false, WasmTarget.Wasm32)]
    [InlineData(Created, true, WasmTarget.Wasm64)]
    [InlineData(Constructed, false, WasmTarget.Wasm64)]
    [InlineData(Constructed, true, WasmTarget.Wasm32)]
    public void TheFirstAndTheLastArrayWithLowerBoundsAreCompiledAsInACleanBuild(string made, bool verify, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        (string Step, string Source)[] steps =
        [
            ("without one", Program(None)),
            ("without one, a method that reads another element", Program(None, "grid[0, 1]")),
            ("with the first", Program(made, "grid[0, 1]")),
            ("with one, a method that reads another element", Program(made)),
            ("after the last is gone", Program(None)),
        ];
        foreach (var (step, source) in steps)
        {
            var options = new CompilerOptions(assets.CompileOptimizedSource("BoundedArrayUnits", source), [assets.CoreLib],
                "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0);
            var clean = Compile(new ServiceCollection().AddNetWasmCompiler(), options);
            var again = Compile(new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory),
                options with { IntermediateOutputPath = "BoundedArrayUnits", CompiledUnits = true, VerifyCompiledUnits = verify });

            Assert.True(clean.AsSpan().SequenceEqual(again), $"{step}: the module differs from a clean build's");
        }
    }

    private static byte[] Compile(IServiceCollection services, CompilerOptions options)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(options).ApplicationModule;
    }
}

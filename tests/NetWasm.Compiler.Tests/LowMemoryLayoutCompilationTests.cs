// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// The runtime links with its native stack below the program's data, at address 0, so native code that overflows the
// stack traps instead of overwriting the data. A program's statics, string literals and type data all sit above it,
// which also leaves the first KiB free of data (wasm-opt's --low-memory-unused), and the program runs from there.
public sealed class LowMemoryLayoutCompilationTests
{
    private static readonly int NativeStackSize = System.Text.Json.JsonElement.Parse(File.ReadAllText(Path.Combine(
        TestAssets.FindRepositoryRoot(), "src", "NetWasm.Runtime.Pack", "runtime", "runtime-policy.json")))
        .GetProperty("nativeStackSizeBytes").GetInt32();

    private const string Source = """
        public static class EntryPoint
        {
            private static int s_counter = 3;
            private static readonly string s_name = "statics";
            private static readonly int[] s_values = [5, 7, 11];

            public static int Run(int input)
            {
                s_counter += input;
                var sum = 0;
                foreach (var value in s_values) sum += value;
                return s_counter + sum + s_name.Length + "literal".Length;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void NothingIsPlacedInTheNativeStack(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LowMemoryLayout", Source);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: FinalWasmOptimization.O3));

        Assert.NotEmpty(compilation.Layouts.DataSegments);
        Assert.All(compilation.Layouts.DataSegments, segment => Assert.True(segment.Address >= NativeStackSize,
            $"a data segment starts at {segment.Address}, below {NativeStackSize}"));
        Assert.True(compilation.StaticDataEnd > NativeStackSize);
        Assert.Equal(3 + 4 + 23 + 7 + 7, ExecuteWithStandardWasiNode(
            compilation.ApplicationModule, assets.Directory, 4, target, compilation.StaticDataEnd));
    }
}

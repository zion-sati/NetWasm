// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// An async method that other async methods await leaves its result in a slot for them. Its separate body, which only such
// awaits reach, knows that, so it stores the result itself: no call passes the known call mode on to be tested.
public sealed class RuntimeAsyncDirectCompletionCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace DirectCompletion;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<int> Number(int depth, int value) =>
                depth == 0 ? value & 15 : await Number(depth - 1, value) + 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<(long, int)> Pair(int depth, int value)
            {
                if (depth == 0) return (value, 1);
                var (sum, count) = await Pair(depth - 1, value);
                return (sum + depth, count + 1);
            }

            private static async Task<int> Both(int value)
            {
                var (sum, count) = await Pair(4, value);
                return await Number(10, value) + (int)sum * count;
            }

            public static int Run(int input) => Both(input).GetAwaiter().GetResult();
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    public void ABodyThatOnlyAwaitsReachStoresItsResultItself(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("DirectCompletion", Source, TestAssets.RepositorySdkVersion, "latest",
            optimize: true, features: ["runtime-async=on"]);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "DirectCompletion.EntryPoint", "Run",
            [new("run", "DirectCompletion.EntryPoint", "Run")], Target: target, Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        var bodies = result.Program.Methods.Values
            .Where(static body => body.Method.Definition is { Name: "Number" or "Pair", RuntimeAsyncBodyOf: not null })
            .ToArray();
        Assert.Equal(["Number", "Pair"], bodies.Select(static body => body.Method.Definition.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(bodies.SelectMany(static body => body.Body.Instructions), static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Complete" });
        // Pair: 7 + 1 + 2 + 3 + 4 = 17 in 5 steps; Number: 7 + 10.
        Assert.Equal(17 * 5 + 17, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 7, target,
            result.StaticDataEnd));
    }
}

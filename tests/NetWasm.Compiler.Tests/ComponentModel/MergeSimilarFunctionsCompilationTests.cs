// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.ComponentModel;

using static CompilerTestSupport;

// NetWasmOptimizerMergeSimilarFunctions runs Binaryen's merge of functions that differ only in constants and call
// targets through the real wasm-opt: copies of a generic method over several classes, which differ in the statics they
// address and in the copies they call, become one function that calls through typed function references, which the
// core validation then allows, and the program computes what it computed unmerged.
public sealed class MergeSimilarFunctionsCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public sealed class A { }
        public sealed class B { }
        public sealed class C { }
        public sealed class D { }

        public static class Totals<T>
        {
            public static int Count;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Step<T>(int value)
            {
                Totals<T>.Count += value;
                return Totals<T>.Count * 3 + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Accumulate<T>(int input)
            {
                var total = 0;
                for (var i = 0; i < input; i++)
                {
                    total += Step<T>(i);
                    if ((total & 1) == 0)
                        total ^= Step<T>(total & 7);
                    else
                        total -= i;
                }
                return total;
            }

            public static int Run(int input) =>
                Accumulate<A>(input) + Accumulate<B>(input + 1) * 3 + Accumulate<C>(input + 2) * 5 +
                Accumulate<D>(input + 3) * 7;
        }
        """;

    [Fact]
    public void MergedCopiesCallThroughFunctionReferencesAndComputeTheSameResult()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("MergeSimilarFunctions", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.Oz));
        var input = Path.Combine(assets.Directory, "linked.wasm");
        File.WriteAllBytes(input, compilation.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var optimizer = services.GetRequiredService<IComponentCoreModuleOptimizer>();
        var wasmTools = services.GetRequiredService<IWasmTools>();
        var separate = Path.Combine(assets.Directory, "separate.wasm");
        var merged = Path.Combine(assets.Directory, "merged.wasm");

        optimizer.Optimize(input, separate, ComponentTarget.Wasm32Wasi02, FinalWasmOptimization.Oz);
        optimizer.Optimize(
            input, merged, ComponentTarget.Wasm32Wasi02, FinalWasmOptimization.Oz, mergeSimilarFunctions: true);

        var separateText = wasmTools.Run("print", separate);
        var mergedText = wasmTools.Run("print", merged);
        Assert.True(mergedText.ExitCode == 0, mergedText.StandardError);
        Assert.DoesNotContain("call_ref", separateText.StandardOutput, StringComparison.Ordinal);
        Assert.Contains("call_ref", mergedText.StandardOutput, StringComparison.Ordinal);
        Assert.True(new FileInfo(merged).Length < new FileInfo(separate).Length);
        // Desktop .NET 11 returns 23792 for 10.
        Assert.Equal(23792, ExecuteWithNode(File.ReadAllBytes(separate), assets.Directory, 10));
        Assert.Equal(23792, ExecuteWithNode(File.ReadAllBytes(merged), assets.Directory, 10));
    }
}

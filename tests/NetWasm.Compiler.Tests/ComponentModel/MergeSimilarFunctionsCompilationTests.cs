// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Layout;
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

    // Copies of a loop that leaves early and ends in an if/else whose arms call different functions, which the loop
    // layout lays out.
    private const string EarlyExitSource = """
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
            private static void Note<T>(int value) => Totals<T>.Count ^= value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Search<T>(int input)
            {
                var total = 0;
                var i = 0;
                for (; i < input; i++)
                {
                    var step = Step<T>(i);
                    if (step > 400) break;
                    if ((step & 1) == 0) total += Step<T>(step & 7);
                    else Note<T>(step);
                }
                return total * 2 + i;
            }

            public static int Run(int input) =>
                Search<A>(input) + Search<B>(input + 1) * 3 + Search<C>(input + 2) * 5 + Search<D>(input + 3) * 7;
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

    // The steps after wasm-opt read the typed references a merged function is called through: an O3 merge takes the
    // loop layout and the operand order, stays valid and computes what desktop computes.
    [Fact]
    public void AMergedModuleTakesTheLoopLayoutAndTheOperandOrder()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("MergeSimilarFunctionsLayout", EarlyExitSource);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O3));
        var input = Path.Combine(assets.Directory, "linked.wasm");
        File.WriteAllBytes(input, compilation.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var wasmTools = services.GetRequiredService<IWasmTools>();
        var merged = Path.Combine(assets.Directory, "merged.wasm");
        services.GetRequiredService<IComponentCoreModuleOptimizer>().Optimize(
            input, merged, ComponentTarget.Wasm32Wasi02, FinalWasmOptimization.O3, mergeSimilarFunctions: true);
        Assert.Contains("call_ref", wasmTools.Run("print", merged).StandardOutput, StringComparison.Ordinal);

        var laidOut = services.GetRequiredService<IWasmLoopBranchLayout>().LayOut(File.ReadAllBytes(merged));
        var ordered = new WasmCommutativeOperandOrder().Order(laidOut.Module);

        Assert.True(laidOut.Counts.Changed > 0, laidOut.Counts.ToString());
        var final = Path.Combine(assets.Directory, "final.wasm");
        File.WriteAllBytes(final, ordered.Module);
        var validated = wasmTools.Run("validate", final);
        Assert.True(validated.ExitCode == 0, validated.StandardError);
        Assert.Equal(Desktop(EarlyExitSource, 10), ExecuteWithNode(ordered.Module, assets.Directory, 10));
    }

    // EntryPoint.Run(input) as desktop .NET runs the same source.
    private static int Desktop(string source, int input)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("MergeSimilarFunctions.Desktop", [CSharpSyntaxTree.ParseText(source)],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext("MergeSimilarFunctions.Desktop", isCollectible: true);
        try
        {
            return (int)context.LoadFromStream(stream).GetType("EntryPoint")!.GetMethod("Run")!.Invoke(null, [input])!;
        }
        finally
        {
            context.Unload();
        }
    }
}

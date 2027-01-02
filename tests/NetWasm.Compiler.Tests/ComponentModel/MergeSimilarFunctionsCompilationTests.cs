// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.ComponentModel;

using static CompilerTestSupport;

// Similar functions share one body in the module of a real compilation (WasmSimilarFunctionMerger): copies of a generic
// method over several classes differ in the statics they address and in the copies they call, and the program computes
// what it computes on desktop .NET.
public sealed class MergeSimilarFunctionsCompilationTests
{
    // Each copy of Mix is large enough for four of them to be worth a shared body.
    private const string Source = """
        using System.Runtime.CompilerServices;

        public sealed class A { }
        public sealed class B { }
        public sealed class C { }
        public sealed class D { }

        public static class Totals<T>
        {
            public static int Count;
            public static long Wide;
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
            private static long Widen<T>(long value) => Totals<T>.Wide = Totals<T>.Wide * 31 + value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Mix<T>(int i)
            {
                var total = i * 7;
                /* turns */
                {
                    total += Step<T>(i);
                    switch (total & 15)
                    {
                        case 0: total ^= Step<T>(total & 63); break;
                        case 1: total -= (int)Widen<T>(total * 5L); break;
                        case 2: total = total * 17 + Step<T>(i ^ 21); break;
                        case 3: total += (int)(Widen<T>(i) >> 3) - Totals<T>.Count; break;
                        case 4: total = (total << 3) - Step<T>(total >> 5); break;
                        case 5: total ^= (int)Widen<T>(Totals<T>.Wide ^ total); break;
                        case 6: total += Step<T>(i * 3) - Step<T>(i + 11) * 5; break;
                        case 7: total = (total ^ (int)Widen<T>(total - i)) + Step<T>(total & 127) * 9; break;
                        case 8: total -= Step<T>(total % 77) ^ Step<T>(i * i); break;
                        case 9: total += (int)(Widen<T>(total | 1L) % 7919) + Totals<T>.Count * 13; break;
                        case 10: total = Step<T>(total >> 9) - (total << 2) + (int)(Totals<T>.Wide >> 40); break;
                        case 11: total ^= Step<T>(~total & 511) * 23 - (int)Widen<T>(i * 257L); break;
                        default: total -= i * Totals<T>.Count + (int)Totals<T>.Wide; break;
                    }
                    if (total > 100000) total = (total % 1009) + Step<T>(total & 15);
                    else if (total < -100000) total = -(total % 2003) - (int)Widen<T>(total & 31);
                    for (var j = i; j > 0; j -= 3) total += (j ^ total) & 255;
                }
                return total ^ Totals<T>.Count ^ (int)Totals<T>.Wide;
            }

            public static int Run(int input)
            {
                var sum = 0;
                for (var i = 0; i < input; i++) sum += Mix<A>(i) + Mix<B>(i + 1) * 3 + Mix<C>(i + 2) * 5 + Mix<D>(i + 3) * 7;
                return sum;
            }
        }
        """;

    // The same with Mix for three classes: too few copies for a shared body.
    private static readonly string ThreeCopies =
        Source.Replace(" + Mix<D>(i + 3) * 7", "", StringComparison.Ordinal);

    // The same with a loop around Mix's calls of the short Step and Widen.
    private static readonly string CallsInALoop =
        Source.Replace("/* turns */", "for (var turn = 0; turn < 3; turn++)", StringComparison.Ordinal);

    [Theory]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Os, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    public void CopiesShareABodyAndComputeTheSameResult(FinalWasmOptimization level, WasmTarget target)
    {
        using var module = Linked.Create(Source, level, target);

        var separate = module.Optimize(merge: false);
        var merged = module.Optimize(merge: true);

        Assert.True(merged.Length < separate.Length - 1000, $"{separate.Length} bytes became {merged.Length}.");
        // Each copy's callees stand in a table.
        Assert.Contains("call_indirect", module.Print(merged), StringComparison.Ordinal);
        Assert.DoesNotContain("call_indirect", module.Print(separate), StringComparison.Ordinal);
        var expected = Desktop(Source, 10);
        Assert.Equal(expected, module.Execute(separate, 10));
        Assert.Equal(expected, module.Execute(merged, 10));
    }

    // A shared body would call them through a table on every turn.
    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void CopiesThatCallShortFunctionsInALoopStayApart(FinalWasmOptimization level)
    {
        using var module = Linked.Create(CallsInALoop, level, WasmTarget.Wasm32);

        var merged = module.Optimize(merge: true);

        Assert.Equal(module.Optimize(merge: false), merged);
        Assert.Equal(Desktop(CallsInALoop, 10), module.Execute(merged, 10));
    }

    // A program in which nothing is worth merging pays nothing.
    [Fact]
    public void AProgramWithTooFewCopiesIsUnchanged()
    {
        using var module = Linked.Create(ThreeCopies, FinalWasmOptimization.Oz, WasmTarget.Wasm32);

        Assert.Equal(module.Optimize(merge: false), module.Optimize(merge: true));
    }

    // The callees stand behind the slots the module's table starts with. A server that sets its memory aside beforehand takes
    // no second table ("wasmtime serve"), and an empty slot and one of another signature still trap.
    [Fact]
    public void TheModuleKeepsItsOneTableAndItsEmptySlots()
    {
        string[] copies = ["0", "1", "2", "3"];
        var work = string.Concat(Enumerable.Repeat("i32.const 1000003 i32.mul ", 120));
        var text = $"""
            (module
              (type $unary (func (param i32) (result i32)))
              (table 6 funcref)
              (elem (i32.const 1) $leaf0 $other)
              (func $other (result i32) i32.const 9)
              {string.Concat(copies.Select(copy => $"(func $leaf{copy} (type $unary) local.get 0 i32.const 1{copy} i32.add)"))}
              {string.Concat(copies.Select(copy => $"(func (export \"copy{copy}\") (type $unary) local.get 0 {work} call $leaf{copy})"))}
              (func (export "through") (param $slot i32) (result i32) i32.const 5 local.get $slot call_indirect (type $unary)))
            """;
        using var assets = TestAssets.Create();
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var (source, path) = (Path.Combine(assets.Directory, "similar.wat"), Path.Combine(assets.Directory, "similar.wasm"));
        File.WriteAllText(source, text);
        var parsed = services.GetRequiredService<IWasmTools>().Run("parse", source, "-o", path);
        Assert.True(parsed.ExitCode == 0, parsed.StandardError);
        var separate = File.ReadAllBytes(path);
        object[][] calls = [.. copies.Select(copy => new object[] { $"copy{copy}", 3 }), .. Enumerable.Range(0, 6).Append(10).Select(slot => new object[] { "through", slot })];

        var merged = services.GetRequiredService<IWasmSimilarFunctionMerger>().Merge(separate);

        Assert.Equal(4, merged.Functions);
        File.WriteAllBytes(path, merged.Module);
        var printed = services.GetRequiredService<IWasmTools>().Run("print", path);
        Assert.Contains("(table (;0;) 10 funcref)", printed.StandardOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("(table (;1;)", printed.StandardOutput, StringComparison.Ordinal);
        var results = BarebonesModule.Call(merged.Module, assets.Directory, calls).Results;
        Assert.Equal(BarebonesModule.Call(separate, assets.Directory, calls).Results, results);
        Assert.Equal(["trap", "15", "trap", "trap", "trap", "trap", "trap"], results[4..]);
    }

    // A compiled application module and the optimizer that finishes it.
    private sealed class Linked(TestAssets assets, ServiceProvider services, FinalWasmOptimization level, WasmTarget target) : IDisposable
    {
        private string Input => Path.Combine(assets.Directory, "linked.wasm");

        public static Linked Create(string source, FinalWasmOptimization level, WasmTarget target)
        {
            var assets = TestAssets.Create();
            var assembly = assets.CompileSource("MergeSimilarFunctions", source);
            var compilation = NetWasmCompiler.Compile(new CompilerOptions(
                assembly, [assets.CoreLib], "EntryPoint", "Run", [], target, Optimization: level));
            var module = new Linked(assets, new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider(), level, target);
            File.WriteAllBytes(module.Input, compilation.ApplicationModule);
            return module;
        }

        public byte[] Optimize(bool merge)
        {
            var output = Path.Combine(assets.Directory, "optimized.wasm");
            services.GetRequiredService<IComponentCoreModuleOptimizer>().Optimize(
                Input, output, target == WasmTarget.Wasm64 ? ComponentTarget.Wasm64Wasi03 : ComponentTarget.Wasm32Wasi03, level,
                mergeSimilarFunctions: merge);
            return File.ReadAllBytes(output);
        }

        public string Print(byte[] module)
        {
            var path = Path.Combine(assets.Directory, "printed.wasm");
            File.WriteAllBytes(path, module);
            var printed = services.GetRequiredService<IWasmTools>().Run("print", path);
            Assert.True(printed.ExitCode == 0, printed.StandardError);
            return printed.StandardOutput;
        }

        public int Execute(byte[] module, int input) => ExecuteWithNode(module, assets.Directory, input, target: target);

        public void Dispose()
        {
            services.Dispose();
            assets.Dispose();
        }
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

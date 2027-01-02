// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A location given more objects, or more values the flow cannot follow, than the receiver flow lists still calls the
// method of the last one's class, which nothing else in the program makes, at the bound and one past it.
public sealed class ReceiverFlowLimitsCompilationTests
{
    [Theory]
    [InlineData(0, FinalWasmOptimization.O0)]
    [InlineData(0, FinalWasmOptimization.O3)]
    [InlineData(1, FinalWasmOptimization.O0)]
    [InlineData(1, FinalWasmOptimization.O3)]
    public void TheLastClassGivenIsCalled(int past, FinalWasmOptimization optimization)
    {
        var objects = ReceiverFlowGraph.MaximumObjects + past;
        var bounds = ReceiverFlowGraph.MaximumBounds + past;
        static string Each(int count, System.Func<int, string> text, string separator = "\n") =>
            string.Join(separator, Enumerable.Range(0, count).Select(text));
        var source = $$"""
            using System.Runtime.CompilerServices;
            public interface ISided { int Sides(); }
            {{Each(objects, static index => $"public sealed class Held{index} : ISided {{ public int Sides() => {index}; }}")}}
            {{Each(bounds, static index => $"public class Given{index} : ISided {{ public int Sides() => {index}; }}")}}
            public static unsafe class EntryPoint
            {
                private static ISided s_held;
                private static ISided s_given;
                private static readonly nint[] s_givers = [{{Each(bounds, static index => $"(nint)(delegate*<Given{index}, void>)&Give{index}", ", ")}}];
                {{Each(bounds, static index => $"private static void Give{index}(Given{index} given) => s_given = given;")}}

                public static int Run(int input)
                {
                    int index = input % 100;
                    if (input < 100)
                    {
                        Hold(index);
                        return s_held.Sides();
                    }
                    Give(index);
                    return s_given.Sides();
                }

                private static void Hold(int index)
                {
                    switch (index)
                    {
                        {{Each(objects, static index => $"case {index}: s_held = new Held{index}(); break;")}}
                    }
                }

                private static void Give(int index)
                {
                    switch (index)
                    {
                        {{Each(bounds, static index => $"case {index}: ((delegate*<Given{index}, void>)s_givers[{index}])(new Given{index}()); break;")}}
                    }
                }
            }
            """;
        using var assets = TestAssets.Create();
        var application = assets.CompileSourceWithCompiler("ReceiverFlowLimits", source, TestAssets.RepositorySdkVersion, "latest",
            optimize: true, allowUnsafe: true);

        var result = NetWasmCompiler.Compile(new CompilerOptions(application, [assets.CoreLib], "EntryPoint", "Run", [], WasmTarget.Wasm32,
            ProjectDirectory: assets.Directory, Optimization: optimization));

        (int Input, int Expected)[] cases =
        [
            (0, 0), (objects - 1, objects - 1),
            (100, 0), (100 + bounds - 1, bounds - 1),
        ];
        Assert.Equal(cases.Select(static one => one.Expected), cases.Select(one =>
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, one.Input, WasmTarget.Wasm32, result.StaticDataEnd)));
    }
}

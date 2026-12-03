// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A foreach over an empty array seen through IEnumerable<T> (an attribute query that finds nothing answers one) never
// runs its body: the enumerator is devirtualized, inlined and scalar-replaced, its bound is the length of `new T[0]`,
// and the inlined MoveNext's `index <u 0` never holds, so what only the body reaches is not compiled. The program's
// result is desktop's.
public sealed class EmptyArrayLoopCompilationTests
{
    private const string Source = """
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace EmptyArrayLoop;
        public sealed class Item { public int Value; }
        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int OnlyTheBodyReachesThis(Item item) => item.Value;

            public static int Run(int input)
            {
                var sum = input;
                foreach (var item in (IEnumerable<Item>)new Item[0]) sum += OnlyTheBodyReachesThis(item);
                return sum;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void TheBodyOfALoopOverAnEmptyArrayIsNotCompiled(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("EmptyArrayLoop", Source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EmptyArrayLoop.EntryPoint", "Run",
            [new("run", "EmptyArrayLoop.EntryPoint", "Run")], Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.DoesNotContain(result.Program.Methods.Values, static body => body.Method.Definition.Name == "OnlyTheBodyReachesThis");
        Assert.Equal(5, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }
}

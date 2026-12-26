// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A hot-reload build runs as the same program without it: its own methods called through the function table, its virtual
// calls through one function a declaration, its type tests asking the runtime.
public sealed class HotReloadCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;

        public interface IShape { int Area(); }
        public abstract class Shape : IShape { public abstract int Area(); public virtual string Name() => "shape"; }
        public sealed class Square(int side) : Shape { public override int Area() => side * side; public override string ToString() => "square"; }
        public sealed class Line : Shape { public override int Area() => throw new InvalidOperationException("line"); public override string Name() => "line"; }
        public struct Point { public int X; public object Tag; }

        public static class EntryPoint
        {
            private static int s_calls;
            private static readonly List<IShape> s_shapes = [new Square(3), new Line()];

            private static T Echo<T>(T value) { s_calls++; return value; }

            private static int Safe(IShape shape)
            {
                try { return shape.Area(); }
                catch (InvalidOperationException error) when (error.Message == "line") { return 100; }
                finally { s_calls++; }
            }

            public static int Run(int value)
            {
                var sum = 0;
                Func<int, int> twice = x => x * 2 + value;
                Action count = () => s_calls += 10;
                count += count;
                count();
                foreach (var shape in s_shapes)
                {
                    sum += Safe(shape);
                    if (shape is Shape named) sum += named.Name().Length;
                    if (shape.GetType() == typeof(Square)) sum += shape.ToString()!.Length;
                    GC.Collect();
                }
                object boxed = Echo(new Point { X = 7, Tag = s_shapes });
                sum += ((Point)boxed).X + (((Point)boxed).Tag == s_shapes ? 1 : 0) + Echo("four").Length;
                return sum + twice(5) + s_calls;
            }
        }
        """;

    // 9 + 5 + 6 for the square, 100 + 4 for the line, 7 + 1 + 4, 10 + value, and 20 + 2 + 2 calls.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AHotReloadBuildRunsAsTheProgramWithoutIt(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, target);

        var plain = NetWasmCompiler.Compile(options);
        var reloading = NetWasmCompiler.Compile(options with { HotReloadAssemblies = ["HotReloadProgram"] });

        Assert.Empty(plain.SlottedFunctions);
        Assert.NotEmpty(reloading.SlottedFunctions);
        ValidateWithNode(reloading.ApplicationModule, assets.Directory);
        Assert.Equal(173, Run(plain));
        Assert.Equal(173, Run(reloading));

        int Run(CompilationResult result) => ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, target,
            result.StaticDataEnd);
    }

    // The module kept for the next compile has no table, so its units serve the next hot-reload build whole.
    [Fact]
    public void AHotReloadBuildIsServedFromItsUnits()
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, WasmTarget.Wasm32) with
        {
            HotReloadAssemblies = ["HotReloadProgram"],
            IntermediateOutputPath = Path.Combine(assets.Directory, "obj"),
            CompiledUnits = true,
        };

        var first = NetWasmCompiler.Compile(options);
        var second = NetWasmCompiler.Compile(options);

        Assert.Equal(first.ApplicationModule, second.ApplicationModule);
        Assert.Equal(first.SlottedFunctions, second.SlottedFunctions);
    }

    [Fact]
    public void AHotReloadBuildAtAnotherLevelFails()
    {
        using var assets = TestAssets.Create();
        var options = Options(assets, WasmTarget.Wasm32) with
        {
            Optimization = FinalWasmOptimization.O1,
            HotReloadAssemblies = ["HotReloadProgram"],
        };

        Assert.Equal(DiagnosticCode.HotReload, Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options)).Diagnostic.Code);
    }

    private static CompilerOptions Options(TestAssets assets, WasmTarget target) => new(
        assets.CompileSource("HotReloadProgram", Source), [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
        Optimization: FinalWasmOptimization.O0);
}

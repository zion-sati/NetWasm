// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Code that only an enum or bool value the program never has would run is left out (VALUE_SET_REACHABILITY_DESIGN.md).
public sealed class ValueSetCutCompilationTests
{
    private const string Marker = "only a negation says this";
    private const string Unmarked = "private static int Negated(int input) => -input;";

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0, true)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1, false)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz, false)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3, false)]
    public void CodeForAKindTheProgramNeverMakesIsLeftOut(WasmTarget target, FinalWasmOptimization optimization, bool kept)
    {
        var (result, module) = Run(Marked(ValueSetReportCompilationTests.Nodes), 7, target, optimization);
        Assert.Equal(8, result);
        // The audit run keeps the code, to check that nothing runs it.
        Assert.Equal(kept || NetWasmCompiler.AuditsValueSets, Holds(module));
    }

    [Fact]
    public void ThePropertyKeepsTheCode()
    {
        var (result, module) = Run(Marked(ValueSetReportCompilationTests.Nodes), 7, WasmTarget.Wasm32, FinalWasmOptimization.Oz,
            new(UntakenBranchElimination: ManagedUntakenBranchElimination.Disabled));
        Assert.Equal(8, result);
        Assert.True(Holds(module));
    }

    // The finished program is checked wherever code is left out: without the check, a value that leads to it would stop the
    // program when it runs.
    [Theory]
    [InlineData(ManagedUntakenBranchElimination.Auto, true)]
    [InlineData(ManagedUntakenBranchElimination.Disabled, false)]
    public void TheFinishedProgramIsCheckedWhereCodeIsLeftOut(ManagedUntakenBranchElimination elimination, bool isChecked)
    {
        using var assets = TestAssets.Create();
        var trace = Path.Combine(assets.Directory, "trace.jsonl");
        NetWasmCompiler.Compile(new CompilerOptions(assets.CompileSource("ValueSetCheckFixture", ValueSetReportCompilationTests.Nodes),
            [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace, Optimization: FinalWasmOptimization.Oz,
            OptimizationOverrides: new(UntakenBranchElimination: elimination)));
        // The audit run leaves nothing out.
        Assert.Equal(isChecked && !NetWasmCompiler.AuditsValueSets,
            File.ReadAllText(Path.Combine(trace + ".passes", "compiler.log.jsonl")).Contains("left out code check", StringComparison.Ordinal));
    }

    // A kind that comes from data can be any, so every kind's code stays.
    [Fact]
    public void AKindFromDataKeepsEveryKindsCode()
    {
        var source = Marked(ValueSetReportCompilationTests.Changing("node.Kind = (Kind)(input * 1);"));
        var (result, module) = Run(source, 1, WasmTarget.Wasm32, FinalWasmOptimization.Oz);
        Assert.Equal(-1, result);
        Assert.True(Holds(module));
    }

    // The array holds null, so only the type test says that Use never gets it. What fails the test may be null, and Use says so.
    [Theory]
    [InlineData("node is Leaf leaf && leaf.More != input", WasmTarget.Wasm32, FinalWasmOptimization.O1, 1, false)]
    [InlineData("node is Leaf leaf && leaf.More != input", WasmTarget.Wasm32, FinalWasmOptimization.Oz, 1, false)]
    [InlineData("node is Leaf leaf && leaf.More != input", WasmTarget.Wasm64, FinalWasmOptimization.O3, 1, false)]
    [InlineData("node is not Leaf", WasmTarget.Wasm32, FinalWasmOptimization.O3, 1004, true)]
    [InlineData("node is not Leaf", WasmTarget.Wasm64, FinalWasmOptimization.Oz, 1004, true)]
    public void CodeForNullIsLeftOutWhereATypeTestPassed(string test, WasmTarget target, FinalWasmOptimization optimization, int expected, bool kept)
    {
        var (result, module) = Run($$"""
            using System;
            using System.Runtime.CompilerServices;

            public class Node { public int Value; }

            public sealed class Leaf : Node { public int More; }

            public static class EntryPoint
            {
                private static readonly Node?[] Nodes = [new Leaf { Value = 1, More = 2 }, null, new Node { Value = 4 }];

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Use(Node? node) => node is null ? Missing("{{Marker}}") : node.Value;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Missing(string text) => text.Length * 0 + 1000;

                public static int Run(int input)
                {
                    var sum = 0;
                    foreach (var node in Nodes)
                    {
                        if ({{test}}) sum += Use(node);
                    }
                    return sum;
                }
            }
            """, 7, target, optimization, optimized: true);
        Assert.Equal(expected, result);
        Assert.Equal(kept || NetWasmCompiler.AuditsValueSets, Holds(module));
    }

    // A value only undefined behavior makes stops the program where its code was, and no handler catches it: it does not run
    // the switch's default. The program makes nodes of two kinds, so no other optimization decides a node's kind.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AValueTheAnalysisCannotSeeStopsTheProgram(WasmTarget target, FinalWasmOptimization optimization)
    {
        var source = ValueSetReportCompilationTests.Changing(
            "Twin.Write(node, input); if (input > 100) node = new Node(Kind.Call, node); " +
            "try { return Evaluate(node, input); } catch (Exception) { return 77; }") + """

            public sealed class Twin
            {
                public int Kind;
                public Twin? Next;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Write(object node, int input) => Unsafe.As<Twin>(node).Kind = input;
            }
            """;
        var failure = Assert.ThrowsAny<Exception>(() => Run(source, 1, target, optimization));
        Assert.Contains("unreachable", failure.Message, StringComparison.Ordinal);
    }

    private static string Marked(string source)
    {
        Assert.Contains(Unmarked, source, StringComparison.Ordinal);
        return source.Replace(Unmarked,
            $"private static int Negated(int input) {{ if (input == 12345) throw new InvalidOperationException(\"{Marker}\"); return -input; }}",
            StringComparison.Ordinal);
    }

    private static bool Holds(byte[] module) => module.AsSpan().IndexOf(Encoding.Unicode.GetBytes(Marker)) >= 0;

    private static (int Result, byte[] Module) Run(string source, int input, WasmTarget target, FinalWasmOptimization optimization,
        WasmOptimizationOverrides? overrides = null, bool optimized = false)
    {
        using var assets = TestAssets.Create();
        // Unoptimized C# keeps `a && b` in a local before it branches.
        var assembly = optimized
            ? assets.CompileSourceWithPortablePdb("ValueSetCutFixture", source, optimize: true)
            : assets.CompileUnsafeSource("ValueSetCutFixture", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: optimization, OptimizationOverrides: overrides));
        return (ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd),
            [.. result.ApplicationModule]);
    }
}

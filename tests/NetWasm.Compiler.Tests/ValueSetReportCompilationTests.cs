// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The value set report (VALUE_SET_REACHABILITY_DESIGN.md, stages V1 and V2) over compiled C#: the report finds what the
// program's values keep out, says any where a value comes from somewhere it does not follow, and changes no output.
public sealed class ValueSetReportCompilationTests
{
    // A program that makes Add nodes only. Rewrite passes a node's own kind on, so a pass over the finished program sees
    // every kind there; following the values from nothing sees one.
    internal const string Nodes = """
        using System;
        using System.Runtime.CompilerServices;

        public enum Kind { Add, Negate, Call, Loop }

        public sealed class Node
        {
            public Kind Kind;
            public Node? Next;
            public Node(Kind kind, Node? next) { Kind = kind; Next = next; }
        }

        public static class EntryPoint
        {
            public static int Run(int input) => Evaluate(Rewrite(new Node(Kind.Add, null)), input);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node Rewrite(Node node) => node.Kind is Kind.Call or Kind.Loop ? Loop(node) : new Node(node.Kind, node.Next);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node Loop(Node node) => new Node(Kind.Loop, new Node(Kind.Negate, node));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Evaluate(Node node, int input)
            {
                switch (node.Kind)
                {
                    case Kind.Add: return input + 1;
                    case Kind.Negate: return Negated(input);
                    case Kind.Call: return Called(node, input);
                    default: return Looped(node, input);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Negated(int input) => -input;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Called(Node node, int input) => Evaluate(node.Next!, input) * 3;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Looped(Node node, int input) => Evaluate(node.Next!, input) * 5;
        }
        """;

    [Fact]
    public void CodeForAKindTheProgramNeverMakesIsReported()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ValueSetNodesFixture", Nodes);

        var traced = Compile(assets, assembly, FinalWasmOptimization.Oz, "nodes");
        using var report = Read(assets, "nodes");

        Assert.Equal(8, ExecuteWithStandardWasiNode(traced.ApplicationModule, assets.Directory, 7, WasmTarget.Wasm32, traced.StaticDataEnd));
        var runs = report.RootElement.GetProperty("runs").EnumerateArray().ToArray();
        Assert.Equal(["nothing", "enum and bool values", "enum and bool values, and null"],
            runs.Select(static run => run.GetProperty("follows").GetString()));
        Assert.Empty(runs[0].GetProperty("unreachedMethods").EnumerateArray());
        Assert.Equal("{0}", Field(runs[1], "Kind"));
        Assert.Equal("{0}", Field(runs[2], "Next"));
        Assert.Equal(["Called", "Loop", "Looped", "Negated"], Unreached(runs[1], assembly));
        Assert.NotEmpty(runs[1].GetProperty("withheldArms").EnumerateArray());
    }

    // The report changes nothing: the module is the one a compile without a trace writes. O0 analyzes each method alone
    // and reports nothing.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void TheModuleIsTheOneWithoutTheReport(FinalWasmOptimization optimization, bool reports)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ValueSetNodesFixture", Nodes);

        var traced = Compile(assets, assembly, optimization, "traced");
        var plain = Compile(assets, assembly, optimization, null);

        Assert.True(plain.ApplicationModule.AsSpan().SequenceEqual(traced.ApplicationModule.AsSpan()));
        Assert.Equal(reports, File.Exists(ReportPath(assets, "traced")));
    }

    // Each of these gives the field a value no comparison in the program shows, so the code for every kind may run.
    [Theory]
    [InlineData("Unsafe.As<Kind, int>(ref node.Kind) = input;")]
    [InlineData("ref var kind = ref node.Kind; kind = (Kind)input;")]
    [InlineData("node.Kind = (Kind)(input * 1);")]
    [InlineData("node.Kind = (Kind)(object)(Kind)input;")]
    [InlineData("node.Kind = new[] { Kind.Add, (Kind)input }[1];")]
    [InlineData("Func<int, Kind> kind = static value => (Kind)value; node.Kind = kind(input);")]
    [InlineData("var pair = new Pair { Kind = (Kind)input }; var copy = pair; node.Kind = copy.Kind;")]
    public void AValueFromElsewhereIsAny(string statement)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileUnsafeSource("ValueSetSourcesFixture", Changing(statement));

        var result = Compile(assets, assembly, FinalWasmOptimization.Oz, "sources");
        using var report = Read(assets, "sources");

        Assert.Equal(-1, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32, result.StaticDataEnd));
        var run = report.RootElement.GetProperty("runs")[1];
        Assert.StartsWith("any: ", Field(run, "Kind"));
        Assert.DoesNotContain("Negated", Unreached(run, assembly));
    }

    // The nodes' program, with the statement changing the first node's kind before the program tests it.
    internal static string Changing(string statement) => Nodes
        .Replace("Evaluate(Rewrite(new Node(Kind.Add, null)), input);", $$"""
            Changed(new Node(Kind.Add, null), input);

            private static int Changed(Node node, int input)
            {
                {{statement}}
                return node.Kind == Kind.Negate ? Negated(input) : Evaluate(node, input);
            }
            """)
        + "\npublic struct Pair { public Kind Kind; public int Number; }\n";

    // An address offset from a class's field may reach the field next to it, which nothing in the program names there. The
    // offset is undefined behavior in a class (docs/spec-deviations.md), so only the report is checked.
    [Fact]
    public void AFieldNextToAnOffsetAddressIsAny()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileUnsafeSource("ValueSetNeighborFixture", """
            using System.Runtime.CompilerServices;

            public enum Kind { Add, Negate }

            public sealed class Pair { public int Number; public Kind Kind; }

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var pair = new Pair { Number = input, Kind = input > 5 ? Kind.Negate : Kind.Add };
                    Unsafe.Add(ref pair.Number, input) = input;
                    return pair.Kind == Kind.Negate ? 1 : 2;
                }
            }
            """);

        Compile(assets, assembly, FinalWasmOptimization.Oz, "neighbor");
        using var report = Read(assets, "neighbor");

        Assert.Equal("any: a field of a type viewed as another, or next to an offset address", Field(report.RootElement.GetProperty("runs")[1], "Kind", "Pair"));
    }

    // The report names a method by its token.
    private static string[] Unreached(JsonElement run, string assembly)
    {
        using var file = new PEReader(File.OpenRead(assembly));
        var metadata = file.GetMetadataReader();
        return
        [
            .. run.GetProperty("unreachedMethods").EnumerateArray().Select(static name => name.GetString()!)
                .Where(static name => name.Contains("]EntryPoint::0x"))
                .Select(name => metadata.GetString(metadata.GetMethodDefinition((MethodDefinitionHandle)MetadataTokens.EntityHandle(
                    Convert.ToInt32(name.Split("::0x")[1][..8], 16))).Name))
                .Order(StringComparer.Ordinal),
        ];
    }

    private static string Field(JsonElement run, string name, string type = "Node") => run.GetProperty("fields").EnumerateArray()
        .Single(field => field.GetProperty("field").GetString()!.EndsWith($"]{type}.{name}", StringComparison.Ordinal))
        .GetProperty("values").GetString()!;

    private static CompilationResult Compile(TestAssets assets, string assembly, FinalWasmOptimization optimization, string? trace) =>
        NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            DiagnosticTracePath: trace is null ? null : Path.Combine(assets.Directory, trace + ".jsonl"), Optimization: optimization));

    private static JsonDocument Read(TestAssets assets, string trace) => JsonDocument.Parse(File.ReadAllText(ReportPath(assets, trace)));

    private static string ReportPath(TestAssets assets, string trace) =>
        Path.Combine(assets.Directory, trace + ".jsonl.passes/03-value-sets.json");
}

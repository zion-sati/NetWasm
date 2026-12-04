// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A field that more delegates reach than a node lists (ReceiverFlowGraph.MaximumObjects) holds a bound instead. While
// every delegate it stands for is one the analysis saw made, an invoke of it calls each such delegate of its type and
// its result is theirs: a property getter table (System.Text.Json's JsonPropertyInfo.Get) stays followed. A delegate
// made where the analysis does not see its target (a virtual method's, through ldvirtftn) makes the invoke's result
// unknown. The audit checks every receiver at run time.
public sealed class ReceiverFlowCappedDelegateCompilationTests
{
    private const int Lambdas = ReceiverFlowGraph.MaximumObjects + 6;

    private static string Source()
    {
        var fills = string.Join("\n", Enumerable.Range(0, Lambdas).Select(static index =>
        {
            var shape = index % 2 == 0 ? "Circle" : "Square";
            return $"        Store.Known = () => new {shape}(); Store.WithUnseen = () => new {shape}();";
        }));
        return $$"""
            using System;
            public interface IVisitor<T> { T Circle(); T Square(); T Triangle(); }
            public abstract class Shape { public abstract T Accept<T>(IVisitor<T> visitor); }
            public sealed class Circle : Shape { public override T Accept<T>(IVisitor<T> visitor) => visitor.Circle(); }
            public sealed class Square : Shape { public override T Accept<T>(IVisitor<T> visitor) => visitor.Square(); }
            public sealed class Triangle : Shape { public override T Accept<T>(IVisitor<T> visitor) => visitor.Triangle(); }
            public sealed class R<TTag> { public readonly int Value; public R(int value) { Value = value; } }
            public sealed class Visitor<TTag> : IVisitor<R<TTag>>
            {
                public R<TTag> Circle() => new(1);
                public R<TTag> Square() => new(2);
                public R<TTag> Triangle() => new(3);
            }
            public sealed class Known; public sealed class WithUnseen;
            public class Factory { public virtual Shape Make() => new Triangle(); }
            public static class Store
            {
                public static Func<Shape> Known = () => new Circle();
                public static Func<Shape> WithUnseen = () => new Circle();
            }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
            {{fills}}
                    Store.WithUnseen = new Factory().Make;
                    return Store.Known().Accept(new Visitor<Known>()).Value + Store.WithUnseen().Accept(new Visitor<WithUnseen>()).Value;
                }
            }
            """;
    }

    public static TheoryData<string, bool, int, FinalWasmOptimization> Sites()
    {
        var data = new TheoryData<string, bool, int, FinalWasmOptimization>();
        foreach (var optimization in new[] { FinalWasmOptimization.O1, FinalWasmOptimization.Oz })
        {
            // The lambdas' circles and squares.
            data.Add("Known", true, 2, optimization);
            // Factory.Make's delegate, made through ldvirtftn, may return any shape.
            data.Add("WithUnseen", false, 3, optimization);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void AnInvokeOfAFieldPastTheCapCallsTheDelegatesTheAnalysisSawMade(string site, bool precise, int targets,
        FinalWasmOptimization optimization)
    {
        var report = Report(optimization);
        Assert.True(report.TryGetValue(site, out var found), $"no generic virtual site for {site}");
        Assert.True((precise, targets) == (found.Precise, found.Targets),
            $"{site}: expected ({precise}, {targets}), found ({found.Precise}, {found.Targets}) {found.Detail}");
    }

    private static readonly Dictionary<FinalWasmOptimization, Dictionary<string, (bool Precise, int Targets, string Detail)>> s_reports = [];
    private static readonly object Gate = new();

    private static Dictionary<string, (bool Precise, int Targets, string Detail)> Report(FinalWasmOptimization optimization)
    {
        lock (Gate)
        {
            if (s_reports.TryGetValue(optimization, out var cached)) return cached;
            using var assets = TestAssets.Create();
            var assembly = assets.CompileSource("ReceiverFlowCappedDelegateFixture", Source());
            var trace = Path.Combine(assets.Directory, "receiver-flow.jsonl");
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace, Optimization: optimization)
            {
                ReceiverFlowAudit = true,
            });
            // The last lambda's square, and Factory.Make's triangle.
            Assert.Equal(5, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1,
                WasmTarget.Wasm32, result.StaticDataEnd));
            using var document = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
            const string marker = "R`1<[ReceiverFlowCappedDelegateFixture]";
            var report = document.RootElement.GetProperty("genericVirtualSites").EnumerateArray()
                .Select(static site => (Declaration: site.GetProperty("declaration").GetString()!,
                    Precise: site.GetProperty("precise").GetBoolean(), Targets: site.GetProperty("targetsByFlow").GetInt32(),
                    Detail: $"cause {site.GetProperty("cause")}, receivers {site.GetProperty("receivers")}"))
                .Where(static site => site.Declaration.Contains("::", System.StringComparison.Ordinal) &&
                    site.Declaration.Contains(marker, System.StringComparison.Ordinal))
                .ToDictionary(static site =>
                {
                    var start = site.Declaration.LastIndexOf(marker, System.StringComparison.Ordinal) + marker.Length;
                    return site.Declaration[start..site.Declaration.IndexOf('>', start)];
                }, static site => (site.Precise, site.Targets, site.Detail));
            s_reports.Add(optimization, report);
            return report;
        }
    }
}

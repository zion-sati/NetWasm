// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The receiver flow analysis's report (RECEIVER_TYPE_FLOW_DESIGN.md, step A) over a program dispatched by flow.
// Enumerable.Select calls the generic virtual Iterator<TSource>.Select<TResult> on its source: admitting every
// constructed Iterator<string> at each Select<string, R> call would instantiate K x M overrides for K sources selected
// into string and M selects from string. Each select here takes one source, so a call's targets do not grow with K.
public sealed class ReceiverFlowReportCompilationTests
{
    private static readonly string[] Elements = ["int", "long", "short", "byte", "double", "float"];

    [Fact]
    public void AProgramHasEachSelectsOwnTargets()
    {
        var (fewInProgram, fewByFlow) = SelectTargets(3);
        var (manyInProgram, manyByFlow) = SelectTargets(6);

        Assert.Equal(fewInProgram, manyInProgram);
        Assert.Equal(fewByFlow, fewInProgram);
        Assert.Equal(manyByFlow, manyInProgram);
    }

    // A compile that fails validation (NW1009 here: the local time zone's file reader needs a world this compile does
    // not select) still leaves the receiver flow report, written before the program is validated.
    [Fact]
    public void ACompileThatFailsValidationStillLeavesTheReport()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReceiverFlowFailedValidationFixture", """
            public static class EntryPoint
            {
                public static int Run(int input) => System.TimeZoneInfo.Local.BaseUtcOffset.Hours + input;
            }
            """);
        var trace = Path.Combine(assets.Directory, "failed-validation.jsonl");

        var failure = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace,
            Optimization: FinalWasmOptimization.Oz)));

        Assert.Equal(DiagnosticCode.ComponentContract, failure.Diagnostic.Code);
        Assert.True(File.Exists(trace + ".passes/03-receiver-flow.json"), "the failed compile left no receiver flow report");
    }

    // A block that ends in a void call and falls into a join passes its stack on as it is: a value it carries keeps
    // its receivers, so the virtual call after the join dispatches only to what reached it. The summarizer pushed a
    // value for the void call, so the heights differed at the join and the value lost its receivers.
    [Fact]
    public void AVoidCallEndingABlockKeepsTheValuesItCarriesIntoAJoin()
    {
        using var assets = TestAssets.Create();
        var assembly = Path.Combine(assets.Directory, "VoidCallJoin.dll");
        File.WriteAllBytes(assembly, VoidCallJoinAssembly());
        var trace = Path.Combine(assets.Directory, "void-call-join.jsonl");

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], WasmTarget.Wasm32,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            DiagnosticTracePath: trace, ProjectDirectory: assets.Directory, Optimization: FinalWasmOptimization.Oz));

        Assert.Equal(4, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            result.StaticDataEnd));
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        var joins = report.RootElement.GetProperty("boundedSites").EnumerateArray()
            .Where(static site => site.GetProperty("site").GetString()!.Contains("EntryPoint", System.StringComparison.Ordinal))
            .SelectMany(static site => site.GetProperty("bounds").EnumerateArray())
            .Where(static bound => bound.GetString()!.Contains("stack height differs", System.StringComparison.Ordinal))
            .ToArray();
        Assert.Empty(joins);
    }

    // Run(input): new Square(); if (input != 0) Nop(); then Area() on the Square across the join. Circle is allocated
    // too, so a lost receiver would dispatch to both.
    private static byte[] VoidCallJoinAssembly()
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName("VoidCallJoin"), typeof(object).Assembly);
        var module = builder.DefineDynamicModule("VoidCallJoin.dll");
        var shape = module.DefineType("Shape", TypeAttributes.Public | TypeAttributes.Abstract);
        var shapeConstructor = shape.DefineDefaultConstructor(MethodAttributes.Family);
        var area = shape.DefineMethod("Area", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Abstract |
            MethodAttributes.NewSlot | MethodAttributes.HideBySig, typeof(int), Type.EmptyTypes);
        TypeBuilder Derived(string name, int value, out ConstructorBuilder constructor)
        {
            var type = module.DefineType(name, TypeAttributes.Public | TypeAttributes.Sealed, shape);
            constructor = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);
            var il = constructor.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, shapeConstructor);
            il.Emit(OpCodes.Ret);
            var method = type.DefineMethod("Area", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                typeof(int), Type.EmptyTypes);
            il = method.GetILGenerator();
            il.Emit(OpCodes.Ldc_I4, value);
            il.Emit(OpCodes.Ret);
            type.DefineMethodOverride(method, area);
            return type;
        }
        var square = Derived("Square", 4, out var squareConstructor);
        var circle = Derived("Circle", 9, out var circleConstructor);
        var entry = module.DefineType("EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var keep = entry.DefineField("Keep", shape, FieldAttributes.Public | FieldAttributes.Static);
        var nop = entry.DefineMethod("Nop", MethodAttributes.Public | MethodAttributes.Static, typeof(void), Type.EmptyTypes);
        nop.SetImplementationFlags(MethodImplAttributes.NoInlining);
        nop.GetILGenerator().Emit(OpCodes.Ret);
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        var code = run.GetILGenerator();
        var join = code.DefineLabel();
        code.Emit(OpCodes.Newobj, circleConstructor);
        code.Emit(OpCodes.Stsfld, keep);
        code.Emit(OpCodes.Newobj, squareConstructor);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Brfalse, join);
        code.Emit(OpCodes.Call, nop);
        code.MarkLabel(join);
        code.Emit(OpCodes.Callvirt, area);
        code.Emit(OpCodes.Ret);
        shape.CreateType();
        square.CreateType();
        circle.CreateType();
        entry.CreateType();
        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }

    // The most targets one Select<string, R> call has in the program and by flow, with K sources and K selects.
    private static (int InProgram, int ByFlow) SelectTargets(int count)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource($"ReceiverFlowSelectFixture{count}", Source(count));
        var trace = Path.Combine(assets.Directory, "receiver-flow.jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace,
            Optimization: FinalWasmOptimization.Oz));

        Assert.Equal(count * 2 + 3, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3,
            WasmTarget.Wasm32, result.StaticDataEnd));
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        var selects = report.RootElement.GetProperty("genericVirtualSites").EnumerateArray()
            .Where(static site => site.GetProperty("declaration").GetString() is { } declaration &&
                declaration.Contains("Iterator`1<primitive:string>", System.StringComparison.Ordinal) &&
                declaration.Contains("]R", System.StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(count, selects.Length);
        Assert.All(selects, static site => Assert.True(site.GetProperty("precise").GetBoolean(), site.ToString()));
        return (selects.Max(static site => site.GetProperty("targetsToday").GetInt32()),
            selects.Max(static site => site.GetProperty("targetsByFlow").GetInt32()));
    }

    private static string Source(int count)
    {
        var source = new StringBuilder("""
            using System.Collections.Generic;
            using System.Linq;

            """);
        for (var index = 0; index < count; index++)
        {
            source.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"public sealed class R{index} {{ public R{index}(string s) {{ S = s; }} public string S {{ get; }} }}");
        }
        source.AppendLine("public static class EntryPoint {");
        for (var index = 0; index < count; index++)
        {
            source.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"    private static IEnumerable<string> S{index}(int n) => new List<{Elements[index]}> {{ ({Elements[index]})n, 2 }}.Select(x => x.ToString());");
        }
        source.AppendLine("    public static int Run(int input) { var total = input;");
        for (var index = 0; index < count; index++)
        {
            source.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"        total += S{index}(input).Select(s => new R{index}(s)).Count();");
        }
        source.AppendLine("        return total; } }");
        return source.ToString();
    }
}

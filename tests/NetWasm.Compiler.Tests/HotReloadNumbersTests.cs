// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// An ordinary compile takes a running program's place only if it knows every type, static address, string, function, table
// slot, descriptor and symbol by the number the program does. All a method's code depends on is in the answers of its
// queries, so a number handed out without regard to the running program's differs in one of them.
public sealed class HotReloadNumbersTests
{
    private const string Program = "HotReloadProgram";

    // Answers that hold a number, or a layout objects of the running program have.
    private static readonly UnitQueryKind[] Numbers =
    [
        UnitQueryKind.ObjectLayout, UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKind.StringTypeId, UnitQueryKind.TypeTypeId,
        UnitQueryKind.ValueLayout, UnitQueryKind.InstanceField, UnitQueryKind.InstanceFieldOfDefinition, UnitQueryKind.StaticField,
        UnitQueryKind.StaticFieldOfDefinition, UnitQueryKind.StringLayout, UnitQueryKind.StaticDataEnd, UnitQueryKind.StaticRootTable,
        UnitQueryKind.TypeTable, UnitQueryKind.TypeObjectAddress, UnitQueryKind.TypeObjectCache, UnitQueryKind.MethodDescriptorAddress,
        UnitQueryKind.FieldDescriptorAddress, UnitQueryKind.MemberDescriptorOffsets, UnitQueryKind.ExceptionObject,
        UnitQueryKind.StaticInitializerGuard, UnitQueryKind.ExceptionMetadata, UnitQueryKind.StackTraceDirectMethodId,
        UnitQueryKind.StackTraceConstructedMethodId, UnitQueryKind.StackTraceLocationSymbols, UnitQueryKind.FunctionAddress,
        UnitQueryKind.StringLiterals,
    ];

    private static readonly UnitQueryKind[] DataAndStart =
    [
        UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKind.StaticDataEnd, UnitQueryKind.StaticRootTable,
        UnitQueryKind.MethodDescriptorAddress, UnitQueryKind.FieldDescriptorAddress, UnitQueryKind.MemberDescriptorOffsets, UnitQueryKind.StringLiterals,
    ];

    // Answers about what the program's code does or is, which an edit may change. A changed one changes the code of the
    // method that asked, which the patch then has, or which starts the program again.
    private static readonly UnitQueryKind[] Facts =
    [
        UnitQueryKind.ObjectLayoutLookup, UnitQueryKind.DataSegments, UnitQueryKind.TypeDescriptors, UnitQueryKind.ConstructedTypeDescriptors,
        UnitQueryKind.ValueTypeDescriptors, UnitQueryKind.MetadataTypeDescriptors, UnitQueryKind.ManagedCallSite, UnitQueryKind.ByRefEffects,
        UnitQueryKind.DispatchCallSite, UnitQueryKind.TypeTestSite, UnitQueryKind.RootMap, UnitQueryKind.EnumMetadata, UnitQueryKind.TargetPlans,
        UnitQueryKind.CallableMethods, UnitQueryKind.Finalizable, UnitQueryKind.DelegateTypes, UnitQueryKind.AllocatingMethod,
        UnitQueryKind.AllocatingConstructedMethod, UnitQueryKind.StructMarshalling, UnitQueryKind.UninitializedObjectTypes,
        UnitQueryKind.HostCallback, UnitQueryKind.JavaScriptAsyncBinding, UnitQueryKind.ObjectArrayDelegateAdapter,
        UnitQueryKind.MemberExecution, UnitQueryKind.NativeImport, UnitQueryKind.NativeCallback,
        // It holds numbers, but a hot-reload build's type tests ask the runtime, so none of its methods asks for it.
        UnitQueryKind.TypeTestRuns,
        UnitQueryKind.StructEquality, UnitQueryKind.StructHashCode,
    ];

    private const string Before = """
        using System;
        using System.Collections.Generic;
        using System.Reflection;

        public static class EntryPoint
        {
            private struct Pair { public int Left; public long Right; }

            private class Shape { public string Name = "shape"; public virtual int Area() => 1; }

            private static class Settings { public static readonly string Text = 7.ToString(); public static int Count = Text.Length; }

            private static readonly List<Func<int, int>> s_steps = [];

            private static T Kept<T>(T value) { s_steps.Add(static step => step); return value; }

            public static int Plain(int value) => value;

            private static int Guarded(int value)
            {
                try { return value > 5 ? throw new InvalidOperationException("guarded") : value; }
                catch (InvalidOperationException caught) when (caught.Message.Length > 3) { return caught.StackTrace!.Length; }
            }

            private static int Edit(int value) => value;

            public static int Run(int value)
            {
                var pair = Kept(new Pair { Left = value, Right = Settings.Count });
                var plain = typeof(EntryPoint).GetMethod("Plain")!;
                object shape = new Shape();
                return Edit(value) + Guarded(value) + pair.Left + (int)pair.Right + ((Shape)shape).Area() + plain.Name.Length +
                    shape.GetType().Name.Length + ((Shape)shape).Name.Length + Kept("kept").Length + s_steps[0](1) + (int)plain.Invoke(null, [value])!;
            }
        }
        """;

    // Types, statics with and without references, strings, a closure, a filter, an array's data and a method. Only a full compile
    // asks for the numbers again, and the first dictionary with such values needs one.
    private static readonly string After = Before.Replace("private static int Edit(int value) => value;", """
        private sealed class Added(int side) : Shape { public static string Last = ""; public static int Made; public override int Area() { Made++; Last += side; return side; } }

            private static int Edit(int value)
            {
                int[] sides = [value, 4, 5, 6, 7];
                var total = 0;
                Func<int, int> add = side => total += new Added(side).Area();
                foreach (var side in sides) add(side);
                try { throw new NotSupportedException("added"); }
                catch (NotSupportedException caught) when (caught.Message == "added") { return total + Kept((byte)2) + Added.Last.Length + new Dictionary<long, Shape>().Count; }
            }
        """, StringComparison.Ordinal);

    // A kind of query that is new belongs in one of the lists, and a number in the first.
    [Fact]
    public void EveryQueryHoldsANumberOrAFact() => Assert.Equal(Enum.GetValues<UnitQueryKind>(), Numbers.Concat(Facts).Order());

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditsCompileKnowsWhatRunsByTheProgramsNumbers(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();

        var running = Compile(assets, memory, target, Before);
        var edited = Compile(assets, memory, target, After);

        Assert.All(running.Where(answer => Numbers.Contains(answer.Key.Kind) && edited.ContainsKey(answer.Key)),
            answer => Assert.Equal((answer.Key, answer.Value), (answer.Key, edited[answer.Key])));
        // The program's methods ask for every number but those only its data and its start hold, which HotReloadPatchTests' edits use.
        Assert.Equal(DataAndStart, Numbers.Except(running.Keys.Select(static query => query.Kind)));
    }

    private static Dictionary<(UnitQueryKind Kind, string Key), UnitAnswer> Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target,
        string source)
    {
        var options = new CompilerOptions(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: FinalWasmOptimization.O0, EmitStackTrace: true)
        {
            HotReloadAssemblies = [Program],
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        var first = memory.InputReport(Program) is null;
        services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
        var report = memory.InputReport(Program) ?? "";
        Assert.True(first || report.Contains("running program: takes", StringComparison.Ordinal), report);
        using var store = services.GetRequiredService<IUnitStoreLoader>().Load(Program);
        var answers = new Dictionary<(UnitQueryKind Kind, string Key), UnitAnswer>();
        foreach (var unit in store.LiveUnits())
        {
            var segment = store.Segments[unit.Segment]!;
            var record = segment.Record(unit.Offset);
            for (var index = 0; index < record.QueryCount; index++)
            {
                var query = segment.Query(record.QueryId(index));
                answers.TryAdd((query.Kind, query.Key.ToString()), query.Answer);
            }
        }
        return answers;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// An edit gives numbers to what it brings, beside a program that runs with its own. No number may be one the program has given
// to something else, whether its first build did or an edit before, and nothing may have a number that is not kept for the next edit.
public sealed class HotReloadGivenNumberTests
{
    private const string Program = "HotReloadGivenNumbers";

    // What an edit may bring of every kind that has a number: types, also generic ones and their parameters, static fields,
    // strings, methods, instantiations, delegates, virtual calls, filters and lines. The program reads generic arguments from
    // the start, so its types' parameters have numbers too.
    private static string Added(int edit) => $$"""
        public interface IStep{{edit}} { int Go(int by); }
        public class Step{{edit}}<T, U> : IStep{{edit}} { public static string Last = "{{edit}}"; public static int Made; public T Held; public virtual int Go(int by) { Made += by; return Made + Last.Length; } }
        public sealed class Long{{edit}} : Step{{edit}}<int, string> { public override int Go(int by) => base.Go(by) + {{edit}}; }
        public enum Shade{{edit}} { Light, Dark = {{edit}} }
        public delegate int Turn{{edit}}(int by);
        """;

    private static string Uses(int edit) => $$"""
        private static int Use{{edit}}(int value)
            {
                IStep{{edit}} step = value > 1 ? new Long{{edit}}() : new Step{{edit}}<long, object>();
                Turn{{edit}} turn = by => step.Go(by) + value;
                try { return turn(2) + typeof(Step{{edit}}<,>).GetGenericArguments().Length + (Shade{{edit}}.Dark.ToString() + step).Length + (value > 100 ? throw new InvalidOperationException() : 0); }
                catch (InvalidOperationException caught) when (caught.Message.Length > {{edit}}) { return caught.StackTrace.Length; }
            }
        """;

    // The first build has one of each, and the third edit no longer uses what the first brought.
    private static readonly int[][] Versions = [[0], [0, 1], [0, 1, 2], [0, 2, 3], [0, 1, 2, 3, 4]];

    private static string Source(int[] edits) => $$"""
        using System;
        {{string.Concat(Enumerable.Range(0, edits.Max() + 1).Select(Added))}}
        public static class EntryPoint
        {
            {{string.Concat(edits.Select(Uses))}}
            private static int Edit(int value) => value{{string.Concat(edits.Select(static edit => $" + Use{edit}(value)"))}};
            public static int Run(int value) => Edit(value) + typeof(System.Collections.Generic.List<int>).GetGenericArguments().Length;
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void IsNeverOneTheProgramHas(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var taken = new TakenProgramNumbers();

        foreach (var version in Versions)
        {
            using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory)
                .AddSingleton<IProgramNumbersReader>(taken).BuildServiceProvider();
            var result = services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(Program, Source(version)),
                [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0, EmitStackTrace: true)
            { HotReloadAssemblies = [Program], IntermediateOutputPath = Program, CompiledUnits = true });
            Assert.True(version.Length == 1 || result.Patch is not null, result.RestartReason);
        }

        Assert.Equal(Versions.Length, taken.Compiles.Count);
        Assert.NotEmpty(taken.Compiles[0].Layouts.MetadataTypeDescriptors);
        Assert.All(taken.Compiles, static compile => HaveNumbersOfTheirOwn(compile.Numbers, compile.Layouts));
        Assert.All(taken.Compiles.Zip(taken.Compiles.Skip(1)), static pair => Keeps(pair.First.Numbers, pair.Second.Numbers));
    }

    private static void HaveNumbersOfTheirOwn(ProgramNumbers numbers, ManagedLayoutSnapshot layouts)
    {
        Assert.Subset(numbers.Types.Values.Select(static type => type.TypeId).ToHashSet(), layouts.TypeDescriptors.Select(static type => type.TypeId.Value)
            .Concat(layouts.ConstructedTypeDescriptors.Select(static type => type.TypeId.Value))
            .Concat(layouts.ValueTypeDescriptors.Select(static type => type.TypeId.Value))
            .Concat(layouts.MetadataTypeDescriptors.Select(static type => type.TypeId.Value)).ToHashSet());
        Assert.Distinct(numbers.Functions.Values);
        Assert.All(numbers.Functions.Values, index => Assert.InRange(index, 0, numbers.NextFunction - 1));
        Assert.Distinct(numbers.Filters.Values);
        Assert.Distinct(numbers.Assemblies);
        var symbols = numbers.StackTraces!;
        var methods = symbols.Methods.Values.Concat(symbols.Instances.Values).ToArray();
        Assert.Distinct(methods);
        // A method's first line may have the method's own.
        Assert.Distinct(methods.Concat(symbols.Lines.SelectMany(static method => method.Value.Locations.Select(static location => location.SymbolId)
            .Concat(method.Value.Retired).Concat(method.Value.Free).Distinct().Where(symbol => symbol != method.Key))));
        var placed = numbers.StaticData.Where(static data => data.Value.Size != 0).OrderBy(static data => data.Value.Address).ToArray();
        Assert.All(placed.Zip(placed.Skip(1)), static pair => Assert.True(pair.First.Value.Address + pair.First.Value.Size <= pair.Second.Value.Address,
            $"{pair.First} reaches into {pair.Second}"));
        Assert.True(placed[^1].Value.Address + placed[^1].Value.Size <= numbers.NextAddress);
    }

    private static void Keeps(ProgramNumbers before, ProgramNumbers after)
    {
        Assert.All(before.Types, type => Assert.Equal(type.Value.TypeId, after.Types[type.Key].TypeId));
        // A type may have two names, as a primitive one does, but both came with it.
        Assert.Empty(after.Types.Where(type => !before.Types.ContainsKey(type.Key)).Select(static type => type.Value.TypeId)
            .Intersect(before.Types.Values.Select(static type => type.TypeId)));
        // A full compile's dispatcher asks only the filters it has, so the function of one that is gone keeps no name. Its index is still not given again.
        var gone = before.Functions.Keys.Except(after.Functions.Keys).ToArray();
        Assert.Subset(before.Filters.Values.Select(AddedFilterFunctionEmitter.FilterSymbol).ToHashSet(), gone.ToHashSet());
        Assert.All(before.Functions.Where(function => !gone.Contains(function.Key)), function => Assert.Equal(function.Value, after.Functions[function.Key]));
        Assert.All(after.Functions.Where(function => !before.Functions.ContainsKey(function.Key)), function => Assert.True(function.Value >= before.NextFunction, function.Key));
        Assert.All(before.Filters, filter => Assert.Equal(filter.Value, after.Filters[filter.Key]));
        Assert.All(before.StaticData.Keys, data => Assert.Contains(data, after.StaticData.Keys));
        Assert.All(before.StackTraces!.Methods, method => Assert.Equal(method.Value, after.StackTraces!.Methods[method.Key]));
        Assert.All(before.StackTraces.Instances, method => Assert.Equal(method.Value, after.StackTraces!.Instances[method.Key]));
        Assert.Equal(before.Assemblies, after.Assemblies.Take(before.Assemblies.Length));
        Assert.Subset(after.StaticRoots.ToHashSet(), before.StaticRoots.ToHashSet());
        Assert.True(after.NextFunction >= before.NextFunction && after.NextAddress >= before.NextAddress);
    }
}

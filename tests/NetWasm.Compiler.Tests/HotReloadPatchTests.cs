// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Each edit is compiled from the last compile and its patch given to one running instance, which must then answer as a
// new start of the edited program does.
public sealed class HotReloadPatchTests
{
    private const string Program = "HotReloadProgram";

    private const string Source = """
        using System;

        public static class EntryPoint
        {
            private static string s_first = "";

            private static string Name(int value) => "one";

            private static int Weight(string text)
            {
                var sum = 0;
                foreach (var character in text) sum = sum * 31 + character;
                return sum;
            }

            public static int Run(int value)
            {
                if (s_first.Length == 0) s_first = Name(value);
                return Weight(Name(value) + value) * 2 + (ReferenceEquals(Name(value), Name(value)) ? 1 : 0);
            }
        }
        """;

    // A new literal, one the program has, another new one, the first again, and halves of a surrogate pair.
    private static readonly string[] Literals =
    [
        """ => "one";""",
        """ => value > 2 ? "a literal no one had" : "nor this";""",
        """ => "";""",
        """ => "another one";""",
        """ => "a literal no one had";""",
        """ => "\uD83D" + "\uDE00\0x";""",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditsLiteralsReachTheRunningProgram(WasmTarget target) => Reloads(target, Literals);

    // The collector runs before every allocation, so it meets the literals a patch added at once.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditsLiteralsOutliveCollections(WasmTarget target) => ReloadsUnderGcStress(target, Literals);

    // A program whose other methods use what the edits of Edit then do, so that no edit needs anything new.
    private const string UsedSource = """
        using System;

        public static class EntryPoint
        {
            private static int s_count;

            private static int Twice(int value) => value * 2;

            private static void Bump(ref int value) => value += 5;

            private static int Sum(int[] values)
            {
                var sum = 0;
                foreach (var value in values) sum += value;
                return sum;
            }

            private static int Guarded(int[] values, int index)
            {
                try { return values[index]; }
                catch (IndexOutOfRangeException) { return -1; }
            }

            private static int Edit(int value) => value;

            public static int Run(int value)
            {
                s_count = value;
                var bumped = value;
                Bump(ref bumped);
                var values = new int[bumped];
                values[1] = Twice(value) + Guarded(values, 99);
                return Sum(values) * 1000 + Edit(value) * 10 + s_count;
            }
        }
        """;

    // Calls, a static field, an argument's address, recursion. None hands an object on, which could change where a virtual
    // call of another method goes.
    private static readonly string[] Uses =
    [
        " => value;",
        " => Twice(value) + 1;",
        " { s_count += Twice(value); return s_count; }",
        " { Bump(ref value); var other = value; Bump(ref other); return value * other; }",
        " => value > 50 ? value : Edit(Twice(value));",
    ];

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditMayUseWhatTheProgramHas(WasmTarget target) => Reloads(target, Uses, UsedSource, "Edit(int value)");

    // Every allocation collects, so a caller that kept a root it did not publish around the edited method loses it.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditThatStartsToCollectKeepsItsCallersRoots(WasmTarget target) =>
        ReloadsUnderGcStress(target, Uses, UsedSource, "Edit(int value)");

    private static void Reloads(WasmTarget target, string[] bodies, string source = Source, string edited = "")
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, bodies, source, edited);

        AssertPatchedAsFresh(assets, target, compiles, ExecutePatchedWithStandardWasiNode(compiles[0].ApplicationModule,
            [.. compiles[1..].Select(compile => compile.Patch!)], assets.Directory, 3, target, compiles[0].StaticDataEnd));
    }

    private static void ReloadsUnderGcStress(WasmTarget target, string[] bodies, string source = Source, string edited = "")
    {
        using var assets = TestAssets.Create();
        var compiles = CompileEdits(assets, target, bodies, source, edited);

        AssertPatchedAsFresh(assets, target, compiles, LinkedHotReloadProgram.Run(assets.Directory, target, compiles[0],
            [.. compiles[1..].Select(compile => compile.Patch!)], 3));
    }

    private static void AssertPatchedAsFresh(TestAssets assets, WasmTarget target, ModuleCompilationResult[] compiles, int[] patched)
    {
        var fresh = compiles.Select(compile =>
            ExecuteWithStandardWasiNode(compile.ApplicationModule, assets.Directory, 3, target, compile.StaticDataEnd)).ToArray();
        Assert.Equal(fresh, patched);
        // Each edit shows at all.
        Assert.All(fresh.Zip(fresh.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
    }

    // The program with each body in turn after the edited method's name, every compile after the first served from the one
    // before it.
    private static ModuleCompilationResult[] CompileEdits(TestAssets assets, WasmTarget target, string[] bodies, string source, string edited)
    {
        var memory = new UnitStoreMemory();
        var compiles = bodies.Select(body => Compile(assets, memory, target,
            source.Replace(edited + bodies[0], edited + body, StringComparison.Ordinal))).ToArray();
        Assert.All(compiles[1..], compile => Assert.True(compile.Module.PatchedLastCompile, compile.Report));
        Assert.All(compiles[1..], compile => Assert.NotNull(compile.Module.Patch));
        return [.. compiles.Select(compile => compile.Module)];
    }

    private static (ModuleCompilationResult Module, string Report) Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        var options = new CompilerOptions(assets.CompileSource(Program, source), [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: FinalWasmOptimization.O0)
        {
            HotReloadAssemblies = [Program],
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        var module = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
        return (module, memory.InputReport(Program) ?? "");
    }
}

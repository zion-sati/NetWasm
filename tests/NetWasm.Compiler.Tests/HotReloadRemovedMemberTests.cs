// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// An edit may remove a member. No code names it any more, but the running program may still show it.
public sealed class HotReloadRemovedMemberTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadRemovedMemberProgram";
    private const string Nothing = "return 0;", Field = "return typeof(Plain).GetField(\"Old\") is null ? 0 : 1000;",
        Property = "return typeof(Plain).GetProperty(\"Later\") is null ? 0 : 1000;", Shown = "return ((Kind)1).ToString().Length * 1000;",
        Method = "try { return typeof(EntryPoint).GetMethod(\"Later\", (System.Reflection.BindingFlags)24, null, Type.EmptyTypes, null) is { } later ? 1000 + (int)later.Invoke(null, [])! : 2000; } catch (Exception) { return 3000; }",
        Listed = "return Enum.GetNames<Kind>().Length * 1000;", Parsed = "return Enum.TryParse<Kind>(\"Two\", out _) ? 1000 : 2000;",
        Entered = "[System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = \"entered\")] public static int Later() => 4;",
        Imported = "[System.Runtime.InteropServices.DllImport(\"outside\")] public static extern int Later(int value);";

    private readonly WholeCompileRecorder _wholeCompiles = new();

    public enum Served { FromTheLastCompile, ByAWholeCompile }

    // The versions of the sources, and how the edit to each one after the first is served.
    public static TheoryData<string, string[], Served[]> Edits { get; } = new()
    {
        { "a field nothing uses", [Source(Nothing, "public static int Old;"), Source(Nothing), Source(Nothing, "public static int Old;")],
            [Served.FromTheLastCompile, Served.FromTheLastCompile] },
        { "a method nothing uses", [Source(Nothing, "public static int Later() => 4;"), Source(Nothing), Source(Nothing, "public static int Later() => 5;")],
            [Served.FromTheLastCompile, Served.FromTheLastCompile] },
        { "a property nothing uses", [Source(Nothing, "public static int Later => 4;"), Source(Nothing), Source(Nothing, "public static int Later => 5;")],
            [Served.FromTheLastCompile, Served.FromTheLastCompile] },
        { "a field that is looked up", [Source(Field, "public static int Old;"), Source(Field), Source(Field), Source(Field, "public static int Old;")],
            [Served.ByAWholeCompile, Served.FromTheLastCompile, Served.ByAWholeCompile] },
        { "a property that is looked up", [Source(Property, "public static int Later => 4;"), Source(Property), Source(Property),
            Source(Property, "public static int Later => 4;")], [Served.ByAWholeCompile, Served.FromTheLastCompile, Served.ByAWholeCompile] },
        { "a method that is looked up", [Source(Method, entry: "public static int Later() => 4;"), Source(Method), Source(Method), Source(Method, entry: "public static int Later() => 5;")],
            [Served.ByAWholeCompile, Served.FromTheLastCompile, Served.ByAWholeCompile] },
        { "a member of an enum that is shown", [Source(Shown, kinds: "One, Two"), Source(Shown), Source(Shown), Source(Shown, kinds: "One, Two")],
            [Served.ByAWholeCompile, Served.FromTheLastCompile, Served.ByAWholeCompile] },
        { "a member of an enum whose names are listed", [Source(Listed, kinds: "One, Two"), Source(Listed), Source(Listed, kinds: "One, Two")],
            [Served.ByAWholeCompile, Served.ByAWholeCompile] },
        { "a member of an enum that is parsed", [Source(Parsed, kinds: "One, Two"), Source(Parsed), Source(Parsed, kinds: "One, Two")],
            [Served.ByAWholeCompile, Served.ByAWholeCompile] },
    };

    public static TheoryData<WasmTarget, string, string[], Served[]> Programs()
    {
        var programs = new TheoryData<WasmTarget, string, string[], Served[]>();
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            foreach (var row in Edits) programs.Add(target, row.Data.Item1, row.Data.Item2, row.Data.Item3);
        return programs;
    }

    // After each edit the program does what a fresh start of the same sources does.
    [Theory]
    [MemberData(nameof(Programs))]
    public void TheProgramNoLongerShowsWhatAnEditRemoved(WasmTarget target, string name, string[] versions, Served[] served)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, versions[0], 0);
        List<byte[]> patches = [];
        List<int> fresh = [programs.Run(assets.Directory, target, running, [], 3)[0]];
        for (var edit = 1; edit < versions.Length; edit++)
        {
            var compile = Compile(assets, memory, target, versions[edit], edit);
            Assert.True(compile.RestartReason is null, $"{name}, edit {edit}: {compile.RestartReason}");
            Assert.Equal((edit, served[edit - 1]), (edit, compile.PatchedLastCompile ? Served.FromTheLastCompile : Served.ByAWholeCompile));
            patches.Add(compile.Patch!);
            fresh.Add(programs.Run(assets.Directory, target, Compile(assets, new(), target, versions[edit], edit), [], 3)[0]);
        }

        Assert.Equal(fresh, programs.Run(assets.Directory, target, running, patches, 3));
    }

    // A host's way into the program, and the program's own out of it, are in what the last compile left.
    [Theory]
    [InlineData(WasmTarget.Wasm32, Entered, "return value;")]
    [InlineData(WasmTarget.Wasm64, Entered, "return value;")]
    [InlineData(WasmTarget.Wasm32, Imported, "return value > 100 ? Plain.Later(1) : value;")]
    [InlineData(WasmTarget.Wasm64, Imported, "return value > 100 ? Plain.Later(1) : value;")]
    public void AMethodThatThePlansNameStartsTheAppAgain(WasmTarget target, string member, string uses)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, target, Source(Nothing, member).Replace("return value;", uses, StringComparison.Ordinal), 0);

        var edited = Compile(assets, memory, target, Source(Nothing), 1);

        Assert.Equal("Plain.Later was removed, and the app still has it", edited.RestartReason);
        Assert.Null(edited.Patch);
    }

    // The user reads which member it was, in the names of the sources.
    [Theory]
    [InlineData(Shown, "", "One, Two", "Kind.Two was removed, and the app can still show its name")]
    [InlineData(Field, "public static int Old;", "One", "Plain.Old was removed, and the app looks for a member by that name")]
    [InlineData(Nothing, Entered, "One", "Plain.Later was removed, and the app still has it")]
    public void TheUserIsToldWhatWent(string ask, string members, string kinds, string told)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, WasmTarget.Wasm32, Source(ask, members, kinds), 0);

        Compile(assets, memory, WasmTarget.Wasm32, Source(ask), 1);

        Assert.Equal(told, _wholeCompiles.Declined[^1].WholeCompileReason);
    }

    private static string Source(string ask, string members = "", string kinds = "One", string entry = "") => $$"""
        using System;
        public enum Kind { {{kinds}} }
        public class Plain { {{members}} }
        public static class EntryPoint
        {
            public static int Run(int value) => Edit(value) + Ask();
            {{entry}}
            private static int Ask() { {{ask}} }
            private static int Edit(int value) { return value; }
        }
        """;

    // The edit's number is in what the program returns.
    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source, int edit)
    {
        var options = new CompilerOptions(assets.CompileSourceWithCompilerAndPdb(Program, source.Replace("return value;", $"return value + {edit};", StringComparison.Ordinal), allowUnsafe: true),
            [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0)
        {
            HotReloadAssemblies = [Program],
            Collector = programs.Collector,
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory)
            .Replace(ServiceDescriptor.Singleton<IWholeCompileReporter>(_wholeCompiles)).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}

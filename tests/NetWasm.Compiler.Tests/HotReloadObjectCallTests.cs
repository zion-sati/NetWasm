// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A hot-reload build's calls of Equals, GetHashCode and ToString on an object call CoreLib's one body for each, however few
// types the program has: written in place they had every override in the program in each caller, and a real application's
// methods came to twelve times their size.
public sealed class HotReloadObjectCallTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadObjectCalls";
    private const string Before = """
        public enum Kind { None, Green }
        public static class EntryPoint
        {
            private static readonly object[] s_values = [Kind.Green, "text", 5];
            private static int Lengths() { var total = 0; foreach (var value in s_values) total += value.ToString().Length; return total; }
            private static bool Same(object left, object right) => left.Equals(right) && left.GetHashCode() == right.GetHashCode();
            private static int Edit(int value) => Lengths();
            public static int Run(int value) => Edit(value) + (Same(s_values[1], "text") ? 100 : 0);
        }
        """;
    // The first call on an object in an edited method, and a type of each kind that answers one.
    private static readonly string After = Before
        .Replace("public enum Kind", """
            public sealed class Added { public override string ToString() => "an added class"; public override bool Equals(object other) => other is Added; public override int GetHashCode() => 9; }
            public struct Pair { public int Side; public override string ToString() => "pair"; }
            public enum Color { Blue }
            public enum Kind
            """, StringComparison.Ordinal)
        .Replace("=> Lengths();", """
            {
                s_values[0] = new Added(); s_values[1] = new Pair { Side = value }; s_values[2] = Color.Blue;
                object made = s_values[0];
                return Lengths() * 1000 + made.ToString().Length + (Same(made, new Added()) ? 500 : 0);
            }
            """, StringComparison.Ordinal);

    [Fact]
    public void EveryCallOnAnObjectCallsTheSharedBody()
    {
        using var assets = TestAssets.Create();

        var program = NetWasmCompiler.Compile(Options(assets, WasmTarget.Wasm32, Before)).Program;

        // An enum's own text is formatted.
        Assert.Equal(["DispatchEquals", "DispatchFormattedToString", "DispatchGetHashCode", "DispatchToString"],
            program.SharedObjectDispatch.Values.Select(static body => body.Definition.Name).Order(StringComparer.Ordinal));
        var bodies = program.SharedObjectDispatch.Values.Select(static body => body.CanonicalName).ToHashSet(StringComparer.Ordinal);
        var calls = program.DispatchCallSites.Values.Where(site => program.SharedObjectDispatch.ContainsKey(site.Declaration.CanonicalName)).ToArray();
        // One in Lengths, three in Same.
        Assert.Equal(["0x06000001", "0x06000002", "0x06000002", "0x06000002"],
            calls.Where(static site => site.SharesObjectDispatch && site.Caller.Contains("EntryPoint", StringComparison.Ordinal))
                .Select(static site => site.Caller[^10..]).Order(StringComparer.Ordinal));
        Assert.Equal(4, calls.Count(site => bodies.Contains(site.Caller) && !site.SharesObjectDispatch));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditsTypesAnswerTheProgramsCalls(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();

        var running = Compile(assets, memory, target, Before);
        var edit = Compile(assets, memory, target, After);

        Assert.True(edit.Patch is not null, edit.RestartReason);
        // "Green", "text" and "5", and the text is the same; then "an added class", "pair" and "Blue" of an edited program.
        Assert.Equal([110, 22_514], programs.Run(assets.Directory, target, running, [edit.Patch], 3));
    }

    // A box the program made before the edit is answered by the shared body the edit writes again. As on desktop, a type
    // the program has that gains an override starts the app again. These programs run without their types' names, so the text of
    // a struct without an override is "type#" and its number, six characters.
    public static TheoryData<string, string, string, int?> BoxEdits { get; } = new()
    {
        { "a struct's override changed", Boxes("public override string ToString() => \"one\";", "Text()"), Boxes("public override string ToString() => \"three\";", "Text() + 100"), 105 },
        { "a struct gains an override", Boxes("", "Text()"), Boxes("public override string ToString() => \"three\";", "Text() + 100"), null },
        { "an enum and a struct boxed for the first time", Boxes("", "Text()"), Boxes("", "Text() * 100 + Boxed(Kind.Green) * 10 + Boxed(new Other { Side = 3 })"), 657 },
        { "a struct with an override added", Boxes("", "Text()"), Boxes("", "Text() * 100 + Boxed(new Added())", "public struct Added { public override string ToString() => \"new\"; }"), 603 },
        { "a struct with a decimal compared for the first time", Boxes("", "Text()"),
            Boxes("", "Text() * 100 + (new Priced { Price = 1.0m }.Equals(new Priced { Price = 1.00m }) ? 7 : 3)", "public struct Priced { public decimal Price; }"), 607 },
        { "a member added to an enum with a box", Boxes("", "Boxed(Kind.Green)"), Boxes("", "Boxed(Kind.Orange) + 100").Replace("None, Green", "None, Green, Orange", StringComparison.Ordinal), 106 },
    };

    private static string Boxes(string member, string edit, string added = "") => $$"""
        {{added}}
        public enum Kind { None, Green }
        public struct Other { public int Side; public override string ToString() => "another"; }
        public struct Size { public int Side; {{member}} }
        public static class EntryPoint
        {
            private static object s_box;
            private static int Text() => (s_box ??= new Size { Side = 1 }).ToString().Length;
            private static int Boxed(object box) => box.ToString().Length;
            private static int Edit(int value) => {{edit}};
            public static int Run(int value) => Edit(value) + (new Other().Side + (int)Kind.None);
        }
        """;

    [Theory]
    [MemberData(nameof(BoxEdits))]
    public void AnswersForBoxesTheProgramHas(string name, string before, string after, int? edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();

            var running = Compile(assets, memory, target, before);
            var edit = Compile(assets, memory, target, after);

            Assert.True((edit.Patch is null) == (edited is null), $"{name}: {edit.RestartReason ?? "patched"}");
            var fresh = Compile(assets, new(), target, after);
            var started = programs.Run(assets.Directory, target, fresh, [], 3)[0];
            if (edit.Patch is not null)
                Assert.Equal((name, edited, edited), (name, started, programs.Run(assets.Directory, target, running, [edit.Patch], 3)[1]));
            else
                Assert.Equal((name, 105), (name, started));
        }
    }

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(Options(assets, target, source) with { IntermediateOutputPath = Program, CompiledUnits = true });
    }

    private CompilerOptions Options(TestAssets assets, WasmTarget target, string source) =>
        new(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: FinalWasmOptimization.O0)
        { HotReloadAssemblies = [Program], Collector = programs.Collector };
}

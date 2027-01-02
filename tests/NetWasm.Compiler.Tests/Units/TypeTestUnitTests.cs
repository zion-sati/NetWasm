// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A method that only tests an object's type depends on the types that match and their numbers, not on what is in them. What else
// it reads of a type, it depends on too. Every compile verifies, so a kept method is also emitted and compared.
public sealed class TypeTestUnitTests
{
    // The library's assembly stays as it is, so only what its methods asked decides whether they are kept.
    private const string LibrarySource = """
        public interface INamed { }

        public static class Library
        {
            public static bool Tests(object value) => value is INamed;

            public static object Casts(object value) => (INamed)value;

            public static bool TestsArray(object value) => value is INamed[];
        }
        """;

    private static string Program(string tile = "public int Width; public int Side = 3;", string other = "", string point = "public int X; public int Y;",
        string types = "", string uses = "") => $$"""
        using System;
        using System.Collections.Generic;

        public static class EntryPoint
        {
            private static int ReadsField(object value) => ((Tile)value).Side;

            private static int Unboxes(object value) => value is Point point ? point.Y : 0;

            private static object Allocates() => new Tile();

            public static int Run(int input)
            {
                var values = new List<object> { new Tile(), new Other(), new Point { Y = input }, new Tile[1], new Other[1] };
                {{uses}}
                var total = 0;
                foreach (var value in values)
                {
                    if (Library.Tests(value)) total += Library.Casts(value).ToString()!.Length;
                    if (Library.TestsArray(value)) total += 100;
                    if (value is Tile) total += ReadsField(value) + ReadsField(Allocates());
                    total += Unboxes(value) * 1000;
                }
                return total;
            }
        }

        public struct Point { {{point}} }
        public sealed class Other {{other}} { }
        public sealed class Tile : INamed { {{tile}} }
        {{types}}
        """;

    // The methods of each assembly in the order they are written, by which their definitions are numbered.
    private static readonly string[] Testing = ["Tests", "Casts", "TestsArray"];
    private static readonly string[] Reading = ["ReadsField", "Unboxes", "Allocates"];
    private const string AddsOne = "values.Add(new Added()); values.Add(new Added[1]);";

    private static readonly string WithAdded = Program(types: "public sealed class Added : INamed { }", uses: AddsOne);
    private static readonly string OtherIsNamed = Program(other: ": INamed");
    private static readonly string Widened = Program(tile: "public long Width; public int Side = 3;");
    private static readonly string WithText = Program(tile: "public string Text; public int Width; public int Side = 3;");

    // The source before the edit and after it, and whether other types match the library's tests after it.
    public static TheoryData<string, string, string, bool, WasmTarget> Edits => new()
    {
        { "adds a type that matches", Program(), WithAdded, true, WasmTarget.Wasm32 },
        { "removes a type that matches", WithAdded, Program(), true, WasmTarget.Wasm64 },
        { "starts to implement the interface", Program(), OtherIsNamed, true, WasmTarget.Wasm64 },
        { "stops implementing the interface", OtherIsNamed, Program(), true, WasmTarget.Wasm32 },
        { "widens the field before the one that is read", Program(), Widened, false, WasmTarget.Wasm32 },
        { "adds a field in front of it", Program(), WithText, false, WasmTarget.Wasm64 },
        { "removes the field in front of it", WithText, Program(), false, WasmTarget.Wasm32 },
        { "widens a struct's field", Program(), Program(point: "public long X; public int Y;"), false, WasmTarget.Wasm64 },
        { "adds a type that does not match", Program(), Program(types: "public sealed class Added { }", uses: AddsOne), false, WasmTarget.Wasm32 },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnEditCompilesTheTestsOfTypesThatMatchAnew(string edit, string source, string edited, bool changes, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSourceWithPortablePdb("Library", LibrarySource);
        var memory = new UnitStoreMemory();
        Compile(assets, library, memory, target, "is compiled first", source);
        var before = Units(memory);

        Compile(assets, library, memory, target, edit, edited);
        var after = Units(memory);

        Assert.Equal(changes ? Testing : [], Testing.Where(method => after[method].Segment != before[method].Segment));
        // The methods that read what is in a type are compiled with its layout as it is now.
        Assert.All(Reading, method => Assert.NotEqual(before[method].Segment, after[method].Segment));
        // What a cast alone asks is no type's layout; what else a method reads of a type keeps its own record.
        Assert.All(Testing, method => Assert.DoesNotContain(after[method].Asked, IsLayout));
        Assert.Contains(UnitQueryKind.TypeTestRuns, after["Tests"].Asked);
        Assert.Contains(UnitQueryKind.InstanceFieldOfDefinition, after["ReadsField"].Asked);
        Assert.Contains(UnitQueryKind.ValueLayout, after["Unboxes"].Asked);
        Assert.Contains(UnitQueryKind.ObjectLayout, after["Allocates"].Asked);
    }

    private static bool IsLayout(UnitQueryKind kind) => kind is UnitQueryKind.ObjectLayout or UnitQueryKind.ObjectLayoutLookup or
        UnitQueryKind.ObjectLayoutOfDefinition or UnitQueryKind.InstanceField or UnitQueryKind.InstanceFieldOfDefinition;

    // Compiles the program with the units of the one before and clean, which must be the same module.
    private static void Compile(TestAssets assets, string library, UnitStoreMemory memory, WasmTarget target, string edit, string source)
    {
        var options = new CompilerOptions(assets.CompileSourceWithPortablePdb(Name, source, references: [library]), [assets.CoreLib, library],
            "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0);
        var clean = Compile(new ServiceCollection().AddNetWasmCompiler(), options);
        var again = Compile(new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory),
            options with { IntermediateOutputPath = Name, CompiledUnits = true, VerifyCompiledUnits = true });

        Assert.True(clean.ApplicationModule.AsSpan().SequenceEqual(again.ApplicationModule), $"An edit that {edit}: the module differs from a clean compile's.");
        Assert.Matches("(?m)^not renumbered: *$", memory.Summary(Name)!);
    }

    private static ModuleCompilationResult Compile(IServiceCollection services, CompilerOptions options)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }

    private const string Name = "Program";

    // The segment that holds each method's unit and the kinds of queries it asked. A kept unit stays in its segment, and one
    // compiled again goes to a new one.
    private static Dictionary<string, (int Segment, UnitQueryKind[] Asked)> Units(UnitStoreMemory memory)
    {
        using var store = new MemoryUnitStoreLoader(memory).Load(Name);
        var units = store.LiveUnits().Select(unit =>
        {
            var segment = store.Segments[unit.Segment]!;
            var record = segment.Record(unit.Offset);
            var asked = new UnitQueryKind[record.QueryCount];
            for (var index = 0; index < asked.Length; index++) asked[index] = segment.Query(record.QueryId(index)).Kind;
            return (Identity: record.Identity.ToString(), segment.Sequence, Asked: asked);
        }).ToArray();
        (int, UnitQueryKind[]) Unit(string type, int method)
        {
            var (_, sequence, asked) = units.Single(unit => unit.Identity.Contains($"{type}::0x{0x06000001 + method:x8}", StringComparison.Ordinal));
            return (sequence, asked);
        }
        return Testing.Select(static (name, index) => (Name: name, Type: "Library", Index: index))
            .Concat(Reading.Select(static (name, index) => (Name: name, Type: "EntryPoint", Index: index)))
            .ToDictionary(static method => method.Name, method => Unit(method.Type, method.Index));
    }
}

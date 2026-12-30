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

// A type that one edit takes away and a later one brings back, other than it was. The running program may have run its static
// constructor and may have its table, so it is no new type. What the program does after each edit is what a fresh start does.
public sealed class HotReloadReturnedTypeTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadReturnedTypes";

    // Its reasons are in the message of a row that is served in another way.
    private readonly WholeCompileRecorder _wholeCompiles = new();

    // What a type was, what it is when it is back, what the program asks of each, and how the two edits are served.
    public static TheoryData<WasmTarget, string, string, string, string, string, string> Edits { get; } = Rows(
        ("a static field more", "public static class Told { public static int Made = 6; }", "Told.Made",
            "public static class Told { public static int Made = 6; public static int Later = 7; }", "Told.Made * 10 + Told.Later", "last, whole"),
        ("another initial value", "public static class Told { public static int Made = 6; }", "Told.Made",
            "public static class Told { public static int Made = 8; }", "Told.Made", "last, whole"),
        ("a method more", "public static class Told { public static int Twice(int x) => x * 2; }", "Told.Twice(value)",
            "public static class Told { public static int Twice(int x) => x * 3; public static int Once(int x) => x; }", "Told.Twice(value) * 10 + Told.Once(value)", "last, last"),
        ("a structure's field more", "public struct Spot { public int X; }", "new Spot { X = value }.X",
            "public struct Spot { public int X; public int Y; }", "new Spot { X = value, Y = 5 }.Y", "last, restart"),
        ("an object's field more", "public class Held { public int First = 4; }", "new Held().First",
            "public class Held { public int First = 4; public int Second = 5; }", "new Held().Second", "restart, last"),
        ("an iterator", "public static class Told { public static System.Collections.Generic.IEnumerable<int> Numbers(int x) { yield return x; yield return 2; } }",
            "Sum(Told.Numbers(value))",
            "public static class Told { public static System.Collections.Generic.IEnumerable<int> Numbers(int x) { yield return x; int kept = x * 2; yield return 30; yield return kept; } }",
            "Sum(Told.Numbers(value))", "restart, whole"));

    // A program that takes edits always has a static constructor, that of what keeps the fields edits add (AddedFields).
    public static TheoryData<WasmTarget, string, string, string, string, string, string> EditsOfAnAddedType { get; } = Rows(
        ("a static field more", "public static class Told { public static int Made = 6; }", "Told.Made",
            "public static class Told { public static int Made = 6; public static int Later = 7; }", "Told.Made * 10 + Told.Later", "last, last, whole"),
        ("a static constructor's other value", "public static class Told { public static int Made; static Told() { Made = 6; } }", "Told.Made",
            "public static class Told { public static int Made; static Told() { Made = 8; } }", "Told.Made", "last, last, whole"),
        ("a structure's field more", "public struct Spot { public int X; }", "new Spot { X = value }.X",
            "public struct Spot { public int X; public int Y; }", "new Spot { X = value, Y = 5 }.Y", "last, last, restart"),
        ("an object's field more", "public class Held { public int First = 4; }", "new Held().First",
            "public class Held { public int First = 4; public int Second = 5; }", "new Held().Second", "last, restart, last"),
        ("another base", "public class Held { public virtual int Size() => 4; } public class More : Held { }", "((Held)new More()).Size()",
            "public class Held { public virtual int Size() => 4; } public class More : Held { public override int Size() => 9; }", "((Held)new More()).Size()", "last, restart, last"),
        ("another interface", "public class Held : System.IDisposable { public void Dispose() => EntryPoint.Seen += 2; }", "Close(new Held())",
            "public class Held : System.IDisposable, System.ICustomFormatter { public void Dispose() => EntryPoint.Seen += 5; public string Format(string format, object value, System.IFormatProvider provider) => \"abc\"; }", "Close(new Held()) * 10 + ((System.ICustomFormatter)new Held()).Format(null, null, null).Length", "last, restart, last"),
        // An array answers too, and its Clone is an intrinsic, which no edit can bring.
        ("another interface that arrays have", "public class Held : System.IDisposable { public void Dispose() => EntryPoint.Seen += 2; }", "Close(new Held())",
            "public class Held : System.IDisposable, System.ICloneable { public void Dispose() => EntryPoint.Seen += 5; public object Clone() => this; }", "Close(((System.ICloneable)new Held()).Clone())", "last, restart, whole"));

    [Theory]
    [MemberData(nameof(Edits))]
    public void IsNotANewOne(WasmTarget target, string name, string before, string asked, string after, string askedAfter, string served)
    {
        Follow(target, name, served, Source(before, asked), Source("", "0"), Source(after, askedAfter));
    }

    // The running program has the type from an edit alone: no whole compile has a number, a layout or a table entry of it.
    [Theory]
    [MemberData(nameof(EditsOfAnAddedType))]
    public void IsNotANewOneWhereAnEditAddedIt(WasmTarget target, string name, string before, string asked, string after, string askedAfter, string served) =>
        Follow(target, name, served, Source("", "0"), Source(before, asked), Source("", "0"), Source(after, askedAfter));

    // The program has no static constructor of its own. The one an edit brings runs once, right before the first access.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheFirstStaticConstructorOfTheAppRunsOnceBeforeTheFirstAccess(WasmTarget target)
    {
        const string told = "public static class Told { public static int Made; static Told() { EntryPoint.Seen++; Made = 6; } }";
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, Source("", "Seen"));
        string[] edits = ["Seen * 1000 + Told.Made * 100 + Told.Made * 10 + Seen", "Seen * 1000 + Told.Made * 100 + Seen + 1"];
        ModuleCompilationResult[] compiles = [.. edits.Select(asked => Compile(assets, memory, target, Source(told, asked)))];

        Assert.All(compiles, static compile => Assert.True(compile.PatchedLastCompile));
        Assert.Equal([0, 661, 1602], programs.Run(assets.Directory, target, running, [.. compiles.Select(static compile => compile.Patch!)], 3));
    }

    private void Follow(WasmTarget target, string name, string served, params string[] versions)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, versions[0]);
        List<byte[]> patches = [];
        List<int> fresh = [programs.Run(assets.Directory, target, running, [], 3)[0]];
        List<string> outcomes = [], restarts = [];
        foreach (var version in versions.Skip(1))
        {
            var edit = Compile(assets, memory, target, version);
            outcomes.Add(edit.Patch is null ? "restart" : edit.PatchedLastCompile ? "last" : "whole");
            var started = programs.Run(assets.Directory, target, Compile(assets, new(), target, version), [], 3)[0];
            if (edit.Patch is { } patch)
            {
                patches.Add(patch);
                fresh.Add(started);
            }
            else
            {
                restarts.Add(edit.RestartReason!);
                (running, patches, fresh) = (edit, [], [started]);
            }
        }

        Assert.Equal(fresh, programs.Run(assets.Directory, target, running, patches, 3));
        Assert.True(served == string.Join(", ", outcomes), $"{name}: {string.Join(", ", outcomes)}; {string.Join("", _wholeCompiles.Declined.Select(static declined => declined.Account))}{string.Join("; ", restarts)}");
    }

    private static TheoryData<WasmTarget, string, string, string, string, string, string> Rows(
        params (string Name, string Before, string Asked, string After, string AskedAfter, string Served)[] edits)
    {
        var rows = new TheoryData<WasmTarget, string, string, string, string, string, string>();
        foreach (var (name, before, asked, after, askedAfter, served) in edits)
        {
            rows.Add(WasmTarget.Wasm32, name, before, asked, after, askedAfter, served);
            rows.Add(WasmTarget.Wasm64, name, before, asked, after, askedAfter, served);
        }

        return rows;
    }

    private static string Source(string type, string asked) => $$"""
        {{type}}
        public static class EntryPoint
        {
            public static int Seen;
            private static int Close(object held) { Seen = 0; ((System.IDisposable)held).Dispose(); return Seen; }
            private static int Sum(System.Collections.Generic.IEnumerable<int> numbers) { int sum = 0; foreach (int number in numbers) sum = sum * 10 + number; return sum; }
            public static int Run(int value) => {{asked}};
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory)
            .Replace(ServiceDescriptor.Singleton<IWholeCompileReporter>(_wholeCompiles)).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib],
            "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0)
        { HotReloadAssemblies = [Program], Collector = programs.Collector, IntermediateOutputPath = Program, CompiledUnits = true });
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Static fields with an initial value that an edit adds to a class of the running program. A field has the value its source
// gives it, also where the program has used the class. Desktop .NET's dotnet watch gives such a field its default. Where a
// static constructor of the class ran already, both do.
public sealed class HotReloadInitialValueTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadInitialValueProgram";

    public static TheoryData<string, string[], int> Edits { get; } = new()
    {
        { "of a class in use", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return ++Plain.Count * 100 + Plain.Read();")], 601 },
        { "of a class not used yet", [Source("", "return value;"), Source("public static int Count = 5;", "return Plain.Count * 100;")], 500 },
        { "that a method of the class reads", [Source("", "return Plain.Read();"),
            Source("public static int Count = 5; public static int Twice() => Count * 2;", "return Plain.Twice() + 100;")], 110 },
        { "beside a field the class has", [Source("public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Old; public static int Count = 5;", "return Plain.Old * 100 + Plain.Count;")], 705 },
        { "of a library's class", [Source("", "return Plain.Read();"),
            Source("public static readonly List<string> All = [];", "Plain.All.Add(Text(value)); GC.Collect(); Text(7); return Plain.All[0].Length * 100 + Plain.All.Count;")], 201 },
        { "an array of constants, across collections", [Source("", "return Plain.Read();"),
            Source("public static readonly int[] All = [4, 5, 6, 7];", "GC.Collect(); Text(7); return Plain.All[3] * 100 + Plain.All.Length;")], 704 },
        { "of a struct", [Source("", "return new Part().Read();"),
            Source("", "return Part.Count * 100 + new Part().Read();", part: "public static int Count = 5;")], 502 },
        { "of a class whose static constructor has not run", [Source("public static int First = 3;", "return value > 100 ? Plain.First : value;"),
            Source("public static int First = 3; public static int Count = 5;", "return Plain.Count * 100 + Plain.First;")], 503 },
        { "of a class whose static constructor ran", [Source("public static int First = 3;", "return Plain.First;"),
            Source("public static int First = 3; public static int Count = 5;", "return Plain.Count * 100 + Plain.First;")], 3 },
        { "another, once the first one's constructor ran", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return Plain.Count;"),
            Source("public static int Count = 5; public static int More = 6;", "return Plain.Count * 100 + Plain.More;")], 500 },
        { "changed once it ran", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return Plain.Count;"),
            Source("public static int Count = 9;", "return Plain.Count * 100;")], 500 },
        { "changed before it ran", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Count = 9;", "return Plain.Count * 100;")], 900 },
        { "taken away once it ran", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return Plain.Count;"),
            Source("public static int Count;", "return Plain.Count * 100;")], 500 },
        { "taken away before it ran", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Count;", "return Plain.Count * 100 + 1;")], 1 },
        { "another, before the first one's constructor ran", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Count = 6; public static int More = 7;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Count = 6; public static int More = 8;", "return Plain.Count * 100 + Plain.More;")], 608 },
        { "a list of constants", [Source("", "return Plain.Read();"),
            Source("public static List<int> All = [4, 5, 6];", "return Plain.All[2] * 100 + Plain.All.Count;")], 603 },
        { "a struct that differs from one the class has", [Source("public static Part Old;", "Plain.Old.Own = 4; return 1;"),
            Source("public static Part Old; public static Part Next = new() { Own = 5 };", "return Plain.Next.Own * 100 + Plain.Old.Own;")], 504 },
        { "from an element of an array the class has", [Source("public static int[] Ids;", "Plain.Ids = [7]; return 1;"),
            Source("public static int[] Ids; public static int[] Twice = [Ids[0], Ids[0] * 2];", "return Plain.Twice[1] * 100 + Plain.Twice[0];")], 1407 },
        // The app's first method uses the array's members, so the edit leaves their rows where they are: one that moves them starts the app again (ModuleShapeFingerprinter).
        { "a rectangular array", [Source(Grids, "return Plain.Used();"),
            Source(Grids + "public static int[,] Grid = new int[2, 3]; public static int Last = Grid[1, 1] + 6;", "return Plain.Used() + Plain.Grid[1, 2] * 100 + Plain.Last;")], 6 },
        { "an array of constants", [Source("", "return Plain.Read();"), Source("public static int[] Ids = [1, 2, 3, 4, 5];", "return Plain.Ids[4] * 100 + Plain.Ids[0];")], 501 },
        { "from a field that the app changed", [Source("public static int Old = 3;", "return Plain.Old = 7;"),
            Source("public static int Old = 3; public static int Twice = Old * 2;", "return Plain.Twice * 100 + Plain.Old;")], 7 },
        { "from a field without a value that the app changed", [Source("public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Old; public static int Twice = Old * 2;", "return Plain.Twice * 100 + Plain.Old;")], 1407 },
        { "of a thread", [Source("", "return Plain.Read();"), Source("[ThreadStatic] public static int Count = 5;", "return Plain.Count * 100;")], 500 },
        { "of a property", [Source("", "return Plain.Read();"), Source("public static string Added { get; set; } = \"p\";", "return (Plain.Added ?? \"\").Length * 100;")], 100 },
        { "of a property that a later edit reads first", [Source("", "return Plain.Read();"), Source("public static string Added { get; set; } = \"p\";", "return Plain.Read();"),
            Source("public static string Added { get; set; } = \"p\";", "return (Plain.Added ?? \"\").Length * 100;")], 100 },
        { "of a property the edit writes", [Source("", "return Plain.Read();"), Source("public static string Added { get; set; } = \"p\";", "Plain.Added += \"qr\"; return Plain.Added.Length * 100;")], 300 },
        { "of a property, once a field's constructor ran", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return Plain.Count;"),
            Source("public static int Count = 5; public static string Added { get; set; } = \"p\";", "return Plain.Count * 100 + (Plain.Added ?? \"\").Length;")], 500 },
        { "another, once the first one that ran is gone", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return Plain.Count;"),
            Source("", "return Plain.Read();"), Source("public static string Added { get; set; } = \"p\";", "return (Plain.Added ?? \"\").Length * 100;")], 100 },
        { "given again, once it ran and was gone", [Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return ++Plain.Count;"),
            Source("", "return Plain.Read();"), Source("public static int Count = 5;", "return Plain.Count * 100;")], 500 },
        { "of a generic class, once the first one that ran is gone", [Source("", "return Box<int>.Read();"), Source("", "return Box<int>.Count;", box: "public static int Count = 5;"),
            Source("", "return Box<int>.Read();"), Source("", "return Box<int>.More * 100 + Box<string>.More;", box: "public static int More = 6;")], 606 },
        { "of a class whose own is gone, once it ran", [Source("public static int Count = 5;", "return Plain.Count;"), Source("", "return Plain.Read();"),
            Source("public static int More = 6;", "return Plain.More * 100;")], 600 },
        { "a lambda", [Source("", "return Plain.Read();"), Source("public static Func<int, int> Add = x => x + 5;", "return Plain.Add(value) * 100;")], 800 },
        { "of a generic class", [Source("", "return Box<int>.Read();"),
            Source("", "return Box<int>.Count * 100 + Box<string>.Count;", box: "public static int Count = 5;")], 505 },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void IsWhatTheSourceSays(string name, string[] versions, int edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, versions[0]);
            var patches = new List<byte[]>();
            foreach (var version in versions.Skip(1))
            {
                var edit = Compile(assets, memory, target, version);
                Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
                patches.Add(edit.Patch!);
            }

            Assert.Equal(edited, programs.Run(assets.Directory, target, running, patches, 3)[^1]);
        }
    }

    // The message goes to the build's output.
    [Theory]
    [InlineData("public static int Count = Make();", "the initial value of Plain.Count runs Plain::Make, which is code of the app")]
    [InlineData("public static object Kept = new Part();", null)]
    [InlineData("public static object Kept = new Made();", "the initial value of Plain.Kept runs Made::.ctor, which is code of the app")]
    [InlineData("public static int Old = 5;", "Plain.Old has an initial value now, and the app has the field already")]
    [InlineData("public static int Count = Started.Value;", "the initial value of Plain.Count reads Started.Value, whose class has a static constructor")]
    [InlineData("public static int Count = System.Threading.Interlocked.Increment(ref EntryPoint.Total);", "the initial value of Plain.Count may change EntryPoint.Total")]
    [InlineData("public static int Count = Held.Library();", "the initial value of Plain.Count calls a delegate, which may run code of the app")]
    [InlineData("public static int Count = Held.Handler();", "the initial value of Plain.Count calls a delegate, which may run code of the app")]
    [InlineData("public static int Count = ((Func<int>)(() => 5))();", "the initial value of Plain.Count calls a delegate, which may run code of the app")]
    [InlineData("public static unsafe int Count = Held.Pointer();", "the initial value of Plain.Count calls a function pointer, which may run code of the app")]
    [InlineData("static Plain() { Count = 5; } public static int Count;",
        "HotReloadInitialValueProgram changed a type or member it had, an attribute, a reference, a resource or its first module initializer")]
    public void OneThatDoesMoreStartsTheAppAgainAndSaysWhy(string field, string? reason)
    {
        const string Old = "public static int Old;";
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, WasmTarget.Wasm32, Source(Old, "return Plain.Old + Started.Value + Held.Point() + new Made().Value;"));

        var edit = Compile(assets, memory, WasmTarget.Wasm32,
            Source(field.Contains(" Old ", StringComparison.Ordinal) ? field : Old + field, "return Plain.Old + Started.Value + Held.Point() + new Made().Value + 1;"));

        Assert.Equal(reason, edit.RestartReason);
        Assert.Equal(reason is null, edit.Patch is not null);
    }

    // The constructor that an edit gave the class may not have run when a later edit changes it, and the fields the class had before may hold what the app stored.
    // Nothing used the class while it had the constructor, so the program has no code for that, and the edit that brings it back changes a
    // method that nothing calls. The app has stored into the field meanwhile.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AConstructorThatComesBackAfterAFieldWasUsedStartsTheAppAgain(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        string[] versions =
        [
            Source("public static int Count = 5;", "return value;"),
            Source("public static int Count = 5;", "return value + 1;"),
            Source("public static int Count; public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Count; public static int Old = 3;", "return value + 2;"),
        ];
        var compiled = versions.Select(version => Compile(assets, memory, target, version)).ToArray();

        Assert.All(compiled[1..^1], edit => Assert.True(edit.Patch is not null, edit.RestartReason));
        Assert.Equal(HasOld, compiled[^1].RestartReason);
        Assert.Null(compiled[^1].Patch);
    }

    [Theory]
    [MemberData(nameof(LaterEdits))]
    public void ALaterEditThatMakesItDoMoreStartsTheAppAgain(string name, string[] versions, string reason)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var compiled = versions.Select(version => Compile(assets, memory, WasmTarget.Wasm32, version)).ToArray();

        Assert.All(compiled[1..^1], edit => Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}"));
        Assert.Equal(reason, compiled[^1].RestartReason);
        Assert.Null(compiled[^1].Patch);
    }

    // A program that starts has run nothing without the constructor, so a later edit of it is like one of any class.
    [Fact]
    public void OnceTheAppStartedAgainTheConstructorIsNotAnEditsAnyMore()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        const string Uses = "return Plain.Old * 100 + Plain.Count;";
        Compile(assets, memory, WasmTarget.Wasm32, Source("public static int Old;", "return Plain.Old = 7;"));
        Compile(assets, memory, WasmTarget.Wasm32, Source("public static int Old; public static int Count = 5;", "return value > 100 ? Plain.Count : value;"));
        var started = Compile(assets, memory, WasmTarget.Wasm32, Source("public static int Old = 3; public static int Count = 5;", "return value > 100 ? Plain.Count : value;"));
        Assert.Equal(HasOld, started.RestartReason);

        var edit = Compile(assets, memory, WasmTarget.Wasm32, Source("public static int Old = 4; public static int Count = 5;", Uses));

        Assert.True(edit.Patch is not null, edit.RestartReason);
        Assert.Equal(405, programs.Run(assets.Directory, WasmTarget.Wasm32, started, [edit.Patch!], 3)[^1]);
    }

    public static TheoryData<string, string[], string> LaterEdits { get; } = new()
    {
        { "a value for a field the class had", [Source("public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Old; public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Old = 3; public static int Count = 5;", "return Plain.Old * 100 + Plain.Count;")], HasOld },
        { "that alone", [Source("public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Old; public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Old = 3; public static int Count = 5;", "return value > 100 ? Plain.Count : value;")], HasOld },
        // The program holds the constants that a constructor stores first. With another value before them it holds none, so the
        // last compile could serve the edit, and only the check of the constructor on that path is in its way.
        { "that alone, after a value the app makes", [Source("public static int Old;", "return Plain.Old = 7;"),
            Source("public static object Kept = new List<int>(); public static int Old;", "return Plain.Kept == null ? 0 : value;"),
            Source("public static object Kept = new List<int>(); public static int Old = 3;", "return Plain.Kept == null ? 0 : value;")], HasOld },
        { "a value for a field an earlier edit added", [Source("", "return Plain.Read();"), Source("public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Old; public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Old = 3; public static int Count = 5;", "return value > 100 ? Plain.Count : value;")], HasOld },
        { "two edits later", [Source("public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Old; public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Old; public static int Count = 9;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Old = 3; public static int Count = 9;", "return value > 100 ? Plain.Count : value;")], HasOld },
        { "a call of the app's code", [Source("", "return Plain.Read();"),
            Source("public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Count = Make();", "return value > 100 ? Plain.Count : value;")],
            "the initial value of Plain.Count runs Plain::Make, which is code of the app" },
        { "a constructor taken away and given again", [Source("", "return Plain.Read();"),
            Source("public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static int Count; public static int Old;", "return Plain.Old = 7;"),
            Source("public static int Count; public static int Old; public static int More = 6;", "return value > 100 ? Plain.More : value;"),
            Source("public static int Count; public static int Old = 3; public static int More = 6;", "return value > 100 ? Plain.More : value;")], HasOld },
        { "a write into an array the class has", [Source("public static int[] Ids;", "Plain.Ids = [7]; return 1;"),
            Source("public static int[] Ids; public static int Count = Ids[0]++;", "return Plain.Count;")], HasObject },
        { "a write into an array the class has, after a value the app makes", [Source("public static int[] Ids;", "Plain.Ids = [7]; return 1;"),
            Source("public static object Kept = new List<int>(); public static int[] Ids; public static int Count = 5;", "return value > 100 ? Plain.Count : value;"),
            Source("public static object Kept = new List<int>(); public static int[] Ids; public static int Count = Ids[0]++;", "return value > 100 ? Plain.Count : value;")], HasObject },
        { "a write into an object the class has", [Source("public static Made Kept;", "Plain.Kept = new(); return 1;"),
            Source("public static Made Kept; public static int Count = Kept.Value++;", "return Plain.Count;")], HasObject },
        { "a write into the array of a list the class has", [Source("public static List<int> Ids;", "Plain.Ids = [7]; return 1;"),
            Source("public static List<int> Ids; public static int Count = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Ids)[0]++;", "return Plain.Count;")], HasObject },
        { "a method that writes into an array the class has", [Source("public static int[] Ids;", "Plain.Ids = [7]; return 1;"),
            Source("public static int[] Ids; public static int Count = System.Threading.Interlocked.Increment(ref Ids[0]);", "return Plain.Count;")], HasObject },
    };

    private const string HasOld = "Plain.Old has an initial value now, and the app has the field already";
    private const string HasObject = "the initial value of Plain.Count may change an object or array that the app has already";

    private const string Grids = "public static int Used() { var grid = new int[2, 3]; return grid[1, 1]; } ";

    private static string Source(string fields, string edit, string part = "", string box = "") => $$"""
        using System;
        using System.Collections.Generic;
        public static class Plain { {{fields}} public static int Read() => 1; public static int Make() => 5; }
        public struct Part { {{part}} public int Own; public int Read() => 2; }
        public class Box<T> { {{box}} public static int Read() => 3; }
        public class Made { public int Value = 4; }
        public static class Started { public static int Value; static Started() { Value = 6; } }
        public delegate int Handler();
        public static unsafe class Held { public static Func<int> Library; public static Handler Handler; public static delegate*<int> Pointer; public static int Point() { delegate*<int> made = &Plain.Make; return made(); } }
        public static class EntryPoint
        {
            public static int Total;
            public static int Run(int value) => Edit(value) + Total;
            private static string Text(int value) => value + "a";
            private static int Edit(int value) { {{edit}} }
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        var options = new CompilerOptions(assets.CompileSourceWithCompilerAndPdb(Program, source, allowUnsafe: true), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: FinalWasmOptimization.O0)
        {
            HotReloadAssemblies = [Program],
            Collector = programs.Collector,
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}

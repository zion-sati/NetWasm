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

// A method that asks for the attributes of the type in a read-only field has the answer in its code where every constructor gives
// the field that type. So an edit of what a constructor stores, or of who writes the field, is one of the method that asks too.
public sealed class HotReloadTypeFieldTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadTypeFieldProgram", Old = "readonly Type _shown = typeof(Old);";

    // Why each compile was one of the whole program.
    private readonly WholeCompileRecorder _wholeCompiles = new();

    public static TheoryData<WasmTarget, string, string, string, int, int> Edits { get; } = Rows(
        (Old, "readonly Type _shown = typeof(New);", "new Held()", 3, 5),
        (Old + " public Held() { }", Old + " public Held() { _shown = typeof(New); }", "new Held()", 3, 5),
        (Old + " public Held() { }", Old + " public Held() { } public Held(int value) { _shown = typeof(New); }", "new Held(value)", 3, 5),
        (Old + " public Held() { }", "readonly Type _shown; public Held() { }", "new Held()", 3, 7),
        // The constructor starts to give the field a type: at its start, and in its code.
        ("readonly Type _shown; public Held() { }", Old + " public Held() { }", "new Held()", 7, 3),
        ("readonly Type _shown; public Held() { }", "readonly Type _shown; public Held() { _shown = typeof(Old); }", "new Held()", 7, 3));

    [Theory]
    [MemberData(nameof(Edits))]
    public void TheMethodThatAsksSeesTheEdit(WasmTarget target, string members, string edited, string made, int before, int after)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, Source(members, "new Held()"));

        var edit = Compile(assets, memory, target, Source(edited, made));

        Assert.True(edit.Patch is not null, edit.RestartReason);
        Assert.Equal([before, after], programs.Run(assets.Directory, target, running, [edit.Patch!], 3));
        Assert.Equal([after], programs.Run(assets.Directory, target, edit, [], 3));
    }

    // One constructor stores another type later, so the type cannot be told, and the program asks while it runs. An edit that takes that
    // store out adds nothing: the other constructor gives the field its type already. The method that asks needs no other code.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ATypeThatCanBeToldAgainNeedsNoWholeCompile(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        static string Storing(string code) => Source($"{Old} public Held() {{ {code} }} public Held(int value) {{ }}", "value < 0 ? new Held(value) : new Held()");
        var running = Compile(assets, memory, target, Storing("_shown = typeof(New);"));

        var edit = Compile(assets, memory, target, Storing(""));

        Assert.True(edit.PatchedLastCompile, string.Join("|", _wholeCompiles.Declined.Select(static declined => declined.Account)));
        Assert.Equal([5, 3], programs.Run(assets.Directory, target, running, [edit.Patch!], 3));
        Assert.Equal([3], programs.Run(assets.Directory, target, edit, [], 3));
    }

    // The first two also ask about a type that can never be told, so the program goes on having such a question.
    public static TheoryData<WasmTarget, string> Asks { get; } = Forms(
        "{ return (Attribute.IsDefined(_shown, typeof(ObsoleteAttribute), false) ? 3 : 5) + (Attribute.IsDefined(EntryPoint.Other, typeof(ObsoleteAttribute), false) ? 1 : 0); }",
        "{ return (_shown.IsDefined(typeof(ObsoleteAttribute), false) ? 3 : 5) + (EntryPoint.Other.IsDefined(typeof(ObsoleteAttribute), false) ? 1 : 0); }",
        "{ var answer = 5; try { Check(ref answer); } catch (InvalidOperationException) { } return answer; } void Check(ref int answer) { if (Attribute.IsDefined(_shown, typeof(ObsoleteAttribute), false)) { answer = 3; throw new InvalidOperationException(); } }");

    // An edit takes the store of another type out, one changes the method that asks, and one brings the store back, which adds nothing
    // that the program lacks. The second could take the answer into the method's code, and nothing would tell the third that it has it.
    // So the method's own edit is one of the whole program.
    [Theory]
    [MemberData(nameof(Asks))]
    public void AStoreThatComesBackAfterAnEditOfTheMethodThatAsksIsSeen(WasmTarget target, string ask)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        const string store = "_shown = typeof(New);";
        ModuleCompilationResult Compiled(string stores, string answer) => Compile(assets, memory, target, Undone(stores, ask.Replace("3", answer, StringComparison.Ordinal)));

        var running = Compiled(store, "3");
        ModuleCompilationResult[] edits = [Compiled("", "3"), Compiled("", "4"), Compiled(store, "4")];

        Assert.All(edits, static edit => Assert.True(edit.Patch is not null, edit.RestartReason));
        Assert.Equal((true, false), (edits[0].PatchedLastCompile, edits[1].PatchedLastCompile));
        Assert.Equal([35, 33, 44, 45], programs.Run(assets.Directory, target, running, [.. edits.Select(static edit => edit.Patch!)], 3));
        Assert.Equal([45], programs.Run(assets.Directory, target, edits[^1], [], 3));
    }

    // So is an edit that adds the method that asks, which has no code of the last whole compile to differ from.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AStoreThatComesBackAfterAnEditThatAddsTheMethodThatAsksIsSeen(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        const string store = "_shown = typeof(New);", asks = "{ return Attribute.IsDefined(_shown, typeof(ObsoleteAttribute), false) ? 3 : 5; }";
        ModuleCompilationResult Compiled(string stores, string ask) => Compile(assets, memory, target, Undone(stores, ask));

        var running = Compiled(store, asks);
        const string added = "=> Also(); private int Also() " + asks;
        ModuleCompilationResult[] edits = [Compiled("", asks), Compiled("", added), Compiled(store, added)];

        Assert.All(edits, static edit => Assert.True(edit.Patch is not null, edit.RestartReason));
        Assert.Equal((true, false), (edits[0].PatchedLastCompile, edits[1].PatchedLastCompile));
        Assert.Equal([35, 33, 33, 35], programs.Run(assets.Directory, target, running, [.. edits.Select(static edit => edit.Patch!)], 3));
        Assert.Equal([35], programs.Run(assets.Directory, target, edits[^1], [], 3));
    }

    private static string Undone(string store, string ask) => $$"""
        using System;
        [Obsolete] public class Old;
        public class New;
        public class Held
        {
            private readonly Type _shown = typeof(Old);
            public Held() { }
            public Held(int value) { {{store}} }
            public int Ask() {{ask}}
        }
        public static class EntryPoint
        {
            public static Type Other = typeof(New);
            private static readonly Type[] s_types = [typeof(Old), typeof(New)];
            public static int Run(int value) => new Held().Ask() * 10 + new Held(value).Ask() + s_types.Length - 2;
        }
        """;

    // An init accessor stores in a read-only field as a constructor does, so nothing else that the edit adds tells it apart: one that
    // stores in another field is served from the last compile. A method that takes the field's address adds that to the program.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnInitAccessorThatStartsToWriteTheFieldIsSeen(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        static string Writing(string field) => Source($$"""
            {{Old}} private Type _first = typeof(Old), _second = typeof(Old);
                public Type Shown { init { {{field}} = value; } }
            """, "new Held { Shown = typeof(New) }");
        var running = Compile(assets, memory, target, Writing("_first"));
        var other = Compile(assets, memory, target, Writing("_second"));
        var edit = Compile(assets, memory, target, Writing("_shown"));

        Assert.True(other.PatchedLastCompile, string.Join("|", _wholeCompiles.Declined.Select(static declined => declined.Account)));
        Assert.False(edit.PatchedLastCompile);
        Assert.Equal([3, 3, 5], programs.Run(assets.Directory, target, running, [other.Patch!, edit.Patch!], 3));
    }

    // Another constructed class gives its field the new type already.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EachConstructedClassHasAnAnswerOfItsOwn(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        const string made = "new Held<New>().Ask() == 5 ? new Held<Old>() : null!";
        var running = Compile(assets, memory, target, Source("readonly Type _shown = typeof(T);", made, "<T>"));

        var edit = Compile(assets, memory, target, Source("readonly Type _shown = typeof(New);", made, "<T>"));

        Assert.True(edit.Patch is not null, edit.RestartReason);
        Assert.Equal([3, 5], programs.Run(assets.Directory, target, running, [edit.Patch!], 3));
        Assert.Equal([5], programs.Run(assets.Directory, target, edit, [], 3));
    }

    // Any method may then write the field, so its value is not told from the constructors any more.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AFieldThatIsNotReadOnlyAnyMoreStartsTheAppAgain(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, target, Source(Old + " public Held Changed() => this;", "new Held()"));

        var edit = Compile(assets, memory, target,
            Source("Type _shown = typeof(Old); public Held Changed() { _shown = typeof(New); return this; }", "new Held()"));

        Assert.Null(edit.Patch);
        Assert.NotNull(edit.RestartReason);
        Assert.Equal([5], programs.Run(assets.Directory, target, edit, [], 3));
    }

    private static TheoryData<WasmTarget, string> Forms(params string[] asks)
    {
        var forms = new TheoryData<WasmTarget, string>();
        foreach (var ask in asks)
        {
            forms.Add(WasmTarget.Wasm32, ask);
            forms.Add(WasmTarget.Wasm64, ask);
        }

        return forms;
    }

    private static TheoryData<WasmTarget, string, string, string, int, int> Rows(
        params (string Members, string Edited, string Made, int Before, int After)[] edits)
    {
        var rows = new TheoryData<WasmTarget, string, string, string, int, int>();
        foreach (var (members, edited, made, before, after) in edits)
        {
            rows.Add(WasmTarget.Wasm32, members, edited, made, before, after);
            rows.Add(WasmTarget.Wasm64, members, edited, made, before, after);
        }

        return rows;
    }

    private static string Source(string field, string made, string parameters = "") => $$"""
        using System;
        [Obsolete] public class Old;
        public class New;
        public class Held{{parameters}}
        {
            private {{field}}
            public int Ask()
            {
                try { return Attribute.IsDefined(_shown, typeof(ObsoleteAttribute), false) ? 3 : 5; }
                catch (ArgumentNullException) { return 7; }
            }
        }
        public static class EntryPoint
        {
            private static readonly Type[] s_types = [typeof(Old), typeof(New)];
            public static int Run(int value) => ({{made}}){{(field.Contains("Changed", StringComparison.Ordinal) ? ".Changed()" : "")}}.Ask() + s_types.Length - 2;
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
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory)
            .Replace(ServiceDescriptor.Singleton<IWholeCompileReporter>(_wholeCompiles)).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}

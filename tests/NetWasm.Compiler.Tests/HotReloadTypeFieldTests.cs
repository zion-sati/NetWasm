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

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A library's code meets a type or a method that an edit of the program adds: wherever the compiler writes what the library's
// code does by the types and methods the program has, the patch has that code too.
public sealed class HotReloadLibraryCodeTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadLibraryCode";

    private const string Library = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public interface IMaker { T Make<T>(T value); }

        public static class Library
        {
            public static Action Stops(IDisposable it) => it.Dispose;
            public static Func<string> Names(object it) => it.ToString;
            public static unsafe int Calls(delegate*<int, int> it, int value) => it(value);
            public static void Stop(IDisposable it) => it.Dispose();
            public static int Makes(IMaker it) => it.Make(3);
            public static object Copies(ICloneable it) => it.Clone();
            public static int Adds(IEnumerable<int> items) { int sum = 0; foreach (var item in items) sum += item; return sum; }
            public static int Counts(ICollection<int> items) => items.Count;
            public static bool Same(IEquatable<string> it, string text) => it.Equals(text);
            public static bool IsStopped(object it) => it is IDisposable;
            public static bool IsText(object it) => it.GetType() == typeof(string);
            public static int Caught(Func<int> it) { try { return it(); } catch (InvalidOperationException) { return 5; } }
            public static object Puts(object[] to, object it) { to[0] = it; return to[0]; }
            public static T New<T>() where T : new() => new T();
            public static int Opens(object it) => (int)it;
            public static int Refers(object it) => Unsafe.Unbox<int>(it);
            public static bool IsObsolete(Type type) => type.IsDefined(typeof(ObsoleteAttribute), false);
        }
        """;

    private const string Stopped = "public sealed class Two : System.IDisposable { public void Dispose() => EntryPoint.Seen += 2; }";

    // What the program does before the edit is worth 3, and what the edit adds 5.
    public static TheoryData<string, string, string, string> Edits { get; } = new()
    {
        { "a delegate of an interface method", "{ Library.Stops(new One())(); return Seen; }", Stopped, "{ Library.Stops(new Two())(); return Seen; }" },
        { "a delegate of a virtual method", "=> Library.Names(new One())().Length;", "public sealed class Two { public override string ToString() => \"three\"; }", "=> Library.Names(new Two())().Length;" },
        { "a call through a pointer", "{ unsafe { return Library.Calls(&Same, value); } }", "public static class Two { public static int More(int value) => value + 2; }", "{ unsafe { return Library.Calls(&Two.More, value); } }" },
        { "a call through a pointer to an added method", "{ unsafe { return Library.Calls(&Same, value); } }", "", "{ unsafe { return Library.Calls(&Added, value); } } private static int Added(int value) => value + 2;" },
        { "an unboxed number", "=> Library.Opens(value);", "public enum Two { Five = 5 }", "=> Library.Opens(Two.Five);" },
        { "a reference to a boxed number", "=> Library.Refers(value);", "public enum Two { Five = 5 }", "=> Library.Refers(Two.Five);" },
        { "a call with one implementation", "{ Library.Stop(new One()); return Seen; }", Stopped, "{ Library.Stop(new Two()); return Seen; }" },
        { "a call of a generic method", "=> Library.Makes(new One());", "public sealed class Two : IMaker { public T Make<T>(T value) { EntryPoint.Seen += 2; return value; } }", "=> Library.Makes(new Two()) + Seen;" },
        { "a copy", "=> ((int[])Library.Copies(new int[value])).Length;", "public sealed class Two : System.ICloneable { public object Clone() => \"three\"; }", "=> ((string)Library.Copies(new Two())).Length;" },
        { "a sequence", "=> Library.Adds(new int[] { value });", "public sealed class Two : System.Collections.Generic.IEnumerable<int> { public System.Collections.Generic.IEnumerator<int> GetEnumerator() { yield return 5; } System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator(); }", "=> Library.Adds(new Two());" },
        { "a collection", "=> Library.Counts(new int[value]);", "", "=> Library.Counts(new System.Collections.Generic.HashSet<int> { 1, 2, 3, 4, 5 });" },
        { "a comparison of texts", "=> Library.Same(\"one\", \"one\") ? 3 : 0;", "public sealed class Two : System.IEquatable<string> { public bool Equals(string text) => true; }", "=> Library.Same(new Two(), \"one\") ? 5 : 0;" },
        { "a type test", "=> Library.IsStopped(\"one\") ? 0 : 3;", Stopped, "=> Library.IsStopped(new Two()) ? 5 : 0;" },
        { "a comparison of types", "=> Library.IsText(\"one\") ? 3 : 0;", "public sealed class Two;", "=> Library.IsText(new Two()) ? 0 : 5;" },
        { "a catch", "=> Library.Caught(() => value);", "public sealed class Two : System.InvalidOperationException;", "=> Library.Caught(() => throw new Two());" },
        { "an array's element", "=> Library.Puts(new object[1], \"one\") is string ? 3 : 0;", "public sealed class Two;", "=> Library.Puts(new Two[1], new Two()) is Two ? 5 : 0;" },
        { "an object of a type argument", "=> Library.New<One>().Value;", "public sealed class Two { public int Value = 5; }", "=> Library.New<Two>().Value;" },
        { "an attribute", "=> Library.IsObsolete(typeof(One)) ? 0 : 3;", "[System.Obsolete] public sealed class Two;", "=> Library.IsObsolete(typeof(Two)) ? 5 : 0;" },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void ALibraryMeetsWhatAnEditAdds(string name, string used, string added, string more)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var library = assets.CompileUnsafeSource("Library", Library);
            var memory = new UnitStoreMemory();
            var before = Source($"private static int Use(int value) {used}", "", "Use(value)");
            var after = Source($"private static int Use(int value) {used} private static int More(int value) {more}", added, "Use(value) * 1000 + More(value)");

            var running = Compile(assets, library, memory, target, before);
            var edit = Compile(assets, library, memory, target, after);

            Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
            Assert.Equal((name, 3005), (name, programs.Run(assets.Directory, target, Compile(assets, library, new(), target, after), [], 3)[0]));
            Assert.Equal([3, 3005], programs.Run(assets.Directory, target, running, [edit.Patch], 3));
        }
    }

    // A build may bring another library, with the same members. Its texts are in the code of those who ask for them, so an edit
    // that changes one is never taken for the edit of a method that nothing calls. One that a delegate calls has a function too,
    // which the library calls directly: then the app starts again, and nothing in it holds the old text.
    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void ALibrarysTextThatChangesIsSeen(WasmTarget target, bool hasFunction)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var source = Source("", "", hasFunction ? "((System.Func<string>)Named.Text)().Length * 10 + Named.Text().Length" : "Named.Text().Length");

        var running = Build("one", memory);
        var edit = Build("three", memory);

        Assert.False(edit.PatchedLastCompile);
        if (hasFunction)
        {
            Assert.Contains("functions of its libraries", edit.RestartReason, StringComparison.Ordinal);
            Assert.Equal([33, 55], [programs.Run(assets.Directory, target, running, [], 3)[0], programs.Run(assets.Directory, target, edit, [], 3)[0]]);
            return;
        }

        Assert.True(edit.Patch is not null, edit.RestartReason);
        Assert.Equal([3, 5], programs.Run(assets.Directory, target, running, [edit.Patch], 3));

        ModuleCompilationResult Build(string text, UnitStoreMemory kept) => Compile(assets, assets.CompileUnsafeSource("Library",
            $$"""{{Library}} public static class Named { public static string Text() => "{{text}}"; }"""), kept, target, source);
    }

    private static string Source(string members, string added, string edit) => $$"""
        public sealed class One : System.IDisposable, IMaker
        {
            public int Value = 3;
            public void Dispose() => EntryPoint.Seen = 3;
            public T Make<T>(T value) => value;
            public override string ToString() => "one";
        }
        {{added}}
        public static class EntryPoint
        {
            public static int Seen;
            private static int Same(int value) => value;
            {{members}}
            private static int Edit(int value) => {{edit}};
            public static int Run(int value) => Edit(value);
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, string library, UnitStoreMemory memory, WasmTarget target, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileUnsafeSource(Program, source, library),
            [assets.CoreLib, library], "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0)
        { HotReloadAssemblies = [Program], Collector = programs.Collector, IntermediateOutputPath = Program, CompiledUnits = true });
    }
}

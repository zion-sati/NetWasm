// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// What an edit of an async method or an iterator does to a call of it that waits in the running program. Desktop .NET takes
// every one of these edits and lets the call go on after the same await or yield; here one that moves it starts the program
// again, and the reason names the method.
public sealed class HotReloadSuspensionEditTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadProgram";
    private const string Got = "s_sum = await gate; return s_sum;";
    private const string Ready = "await Task.FromResult(1); ";
    private const string Kept = "int a = value; int got = await gate; return a + got;";

    // The body before and after the edit, and what the edit returns: the old call's result in thousands and a new call's.
    public static TheoryData<string, string, string, int?> Awaits { get; } = new()
    {
        { "code after changed", Got, "s_sum = await gate; return s_sum + 100;", 105105 },
        { "awaited call changed", Got, "s_sum = await Same(gate); return s_sum;", 5005 },
        { "await added after", Got, "s_sum = await gate; " + Ready + "return s_sum + 100;", 105105 },
        { "await added before", Got, Ready + Got, null },
        { "await removed", Ready + Got, Got, null },
        { "await moved", Ready + Got, "s_sum = await gate; " + Ready + "return s_sum;", null },
        { "last await removed", Got, "return gate.Result;", null },
        { "code after changed with a local kept", Kept, "int a = value; int got = await gate; return a + got + 100;", 106106 },
        { "await added after a local kept", Kept, "int a = value; s_sum = await gate; " + Ready + "return a + s_sum;", 6006 },
        { "await added before with a local kept", Kept, Ready + Kept, null },
        { "kept closure holds one more", Held("a"), Held("a + b"), null },
        { "kept closure holds one less", Held("a + b"), Held("a"), null },
        { "another local kept", Kept, "int a = value; int b = s_gate.GetHashCode() & 0; int got = await gate; return a + b + got;", null },
    };

    // The body before and after the edit, and what an iterator that gave its first value gives next.
    public static TheoryData<string, string, string, int?> Yields { get; } = new()
    {
        { "yielded value changed", "yield return 1; yield return 2;", "yield return 1; yield return 102;", 102 },
        { "yield added after", "yield return 1; yield return 2;", "yield return 1; yield return 2; yield return 3;", 2 },
        { "yield added before", "yield return 1; yield return 2;", "yield return 0; yield return 1; yield return 2;", null },
        { "yield added between", "yield return 1; yield return 2;", "yield return 1; yield return 5; yield return 2;", null },
        { "yield removed", "yield return 0; yield return 1; yield return 2;", "yield return 1; yield return 2;", null },
        { "yields moved", "yield return 1; yield return 2;", "yield return 2; yield return 1;", null },
        { "yield added after with a local kept", "int a = s_sum; yield return 1; yield return a;", "int a = s_sum; yield return 1; yield return a; yield return 3;", 0 },
        { "kept closure holds one more", HeldItems("a"), HeldItems("a + b"), null },
        { "yield added before with a local kept", "int a = s_sum; yield return 1; yield return a;", "int a = s_sum; yield return 0; yield return 1; yield return a;", null },
    };

    // The lambda is made after the wait, from locals that a closure holds from before it.
    private static string Held(string captured) =>
        $"int a = value, b = 2; int got = await gate; System.Func<int> held = () => {captured}; a++; b++; return held() + b + got;";

    private static string HeldItems(string captured) =>
        $"int a = 1, b = 2; yield return 1; System.Func<int> held = () => {captured}; a++; b++; yield return held() + b;";

    // As the SDK compiles async methods, and as the C# compiler rewrites them for other builds.
    [Theory]
    [MemberData(nameof(Awaits))]
    public void ACallThatAwaitsGoesOnOrTheProgramStartsAgain(string name, string before, string after, int? edited) =>
        Check(name, Waits(before, Start), Waits(after, Finish), edited, "EntryPoint.Work", "runtime-async=on");

    [Theory]
    [MemberData(nameof(Awaits))]
    public void ARewrittenCallThatAwaitsGoesOnOrTheProgramStartsAgain(string name, string before, string after, int? edited) =>
        // A local that is kept, and what is awaited, are fields of the method's state machine, whose layout an edit cannot change.
        Check(name, Waits(before, Start), Waits(after, Finish), name is "await added after a local kept" ? null : edited,
            name is "await added after a local kept" or "another local kept" or "last await removed" ||
                name.StartsWith("kept closure", StringComparison.Ordinal) ? "" : "EntryPoint.Work");

    [Theory]
    [MemberData(nameof(Yields))]
    public void AnIteratorGoesOnOrTheProgramStartsAgain(string name, string before, string after, int? edited) =>
        // The closure is a field of the iterator, so the reason is that a member of it changed.
        Check(name, Items(before, First), Items(after, Second), edited, name == "kept closure holds one more" ? "changed a type or member" : "EntryPoint.Items",
            "runtime-async=on");

    // No whole compile has recorded where one waits that an edit adds, so the edit itself has to, or a later one would move its places unseen.
    [Theory]
    [InlineData("yield return 1; yield return 102;", 102)]
    [InlineData("yield return 1; yield return 2; yield return 3;", 2)]
    [InlineData("yield return 0; yield return 1; yield return 2;", null)]
    public void AnIteratorThatAnEditAddsGoesOnOrTheProgramStartsAgain(string later, int? edited)
    {
        const string Known = "static IEnumerable<int> Known() { yield return 5; } ";
        static string Added(string items) => $"{Known} static IEnumerable<int> Items() {{ {items} }}";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, Source(Known, "s_items = Known().GetEnumerator(); s_items.MoveNext(); return s_items.Current;"), []);
            var added = Compile(assets, memory, target, Source(Added("yield return 1; yield return 2;"), "s_items = Items().GetEnumerator(); s_items.MoveNext(); return s_items.Current;"), []);
            var edit = Compile(assets, memory, target, Source(Added(later), Second), []);

            Assert.True(added is { Patch: not null, PatchedLastCompile: true }, added.RestartReason ?? "compiled whole");
            Assert.True((edit.Patch is null) == (edited is null), edit.RestartReason ?? "patched");
            if (edit.Patch is null) Assert.Contains("EntryPoint.Items", edit.RestartReason, StringComparison.Ordinal);
            else Assert.Equal([5, 1, edited ?? 0], programs.Run(assets.Directory, target, running, [added.Patch, edit.Patch], 3));
        }
    }

    // An async method that an edit adds waits in the running program too.
    [Theory]
    [InlineData("s_sum = await gate; return s_sum + 100;", 105105)]
    [InlineData(Ready + Got, null)]
    public void AnAsyncMethodThatAnEditAddsGoesOnOrTheProgramStartsAgain(string later, int? edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, Source("", "return 1;"), ["runtime-async=on"]);
            var added = Compile(assets, memory, target, Waits(Got, Start), ["runtime-async=on"]);
            var edit = Compile(assets, memory, target, Waits(later, Finish), ["runtime-async=on"]);

            Assert.True(added.Patch is not null, added.RestartReason);
            Assert.True((edit.Patch is null) == (edited is null), edit.RestartReason ?? "patched");
            if (edit.Patch is null) Assert.StartsWith("the edit changes where EntryPoint.Work waits", edit.RestartReason, StringComparison.Ordinal);
            else Assert.Equal([1, 2, edited ?? 0], programs.Run(assets.Directory, target, running, [added.Patch, edit.Patch], 3));
        }
    }

    // A call goes on in a method that an edit took out, so its places stay known, and a method that comes back with others starts the program
    // again. One that stays and waits no more does so at once (the rows "last await removed"), as does an iterator that goes, for its class
    // goes with it (HotReloadReturnedTypeTests).
    [Theory]
    [InlineData("")]
    [InlineData("runtime-async=on")]
    public void AMethodThatComesBackDoesNotGetOtherPlacesUnderACall(string feature)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            string[] features = feature.Length == 0 ? [] : [feature];
            string[] versions = [Waits(Got, Start), Source("", "return 1;"), Waits(Ready + Got, Finish)];

            var compiled = versions.Select(source => Compile(assets, memory, target, source, features)).ToArray();

            Assert.True(compiled[1].Patch is not null, compiled[1].RestartReason);
            Assert.Null(compiled[2].Patch);
            Assert.StartsWith("the edit changes where EntryPoint.Work waits", compiled[2].RestartReason, StringComparison.Ordinal);
        }
    }

    // The same for an async iterator, which waits at its yields and at its awaits.
    public static TheoryData<string, string, string, int?> AsyncYields { get; } = new()
    {
        { "yielded value changed", "yield return 1; " + Ready + "yield return 2;", "yield return 1; " + Ready + "yield return 102;", 102 },
        { "yield added before", "yield return 1; " + Ready + "yield return 2;", "yield return 0; yield return 1; " + Ready + "yield return 2;", null },
        { "yield removed", "yield return 0; yield return 1; " + Ready + "yield return 2;", "yield return 1; " + Ready + "yield return 2;", null },
        { "await added before", "yield return 1; " + Ready + "yield return 2;", Ready + "yield return 1; " + Ready + "yield return 2;", null },
    };

    [Theory]
    [MemberData(nameof(AsyncYields))]
    public void AnAsyncIteratorGoesOnOrTheProgramStartsAgain(string name, string before, string after, int? edited)
    {
        const string First = "if (s_later is null) { s_later = Later().GetAsyncEnumerator(); _ = s_later.MoveNextAsync().Result; } return s_later.Current;";
        const string Next = "return s_later.MoveNextAsync().Result ? s_later.Current : 0;";
        static string Later(string items) => $"static IAsyncEnumerator<int> s_later; static async IAsyncEnumerable<int> Later() {{ {items} }}";
        Check(name, Source(Later(before), First), Source(Later(after), Next), edited, "EntryPoint.Later", "runtime-async=on");
    }

    private const string Start = "s_task ??= Work(s_gate.Task, 1); return s_task.IsCompleted ? 1 : 2;";
    private const string Finish = "s_gate.TrySetResult(5); return s_task.Result * 1000 + Work(s_gate.Task, 1).Result;";
    private const string First = "if (s_items is null) { s_items = Items().GetEnumerator(); s_items.MoveNext(); } return s_items.Current;";
    // An await of a virtual call asks the override that runs to answer at once, without a task. One that is written without async
    // must decline that, or the first async override it calls answers instead. The program has none before the edit.
    [Theory]
    [InlineData("public override Task<int> Load(int value) { var other = new First().Load(100); return Task.FromResult(7 + other.Result); }", 1108)]
    [InlineData("public override Task<int> Load(int value) => new First().Load(7);", 1008)]
    [InlineData("public override async Task<int> Load(int value) { await Task.FromResult(0); return 7; }", 1008)]
    public void AnAwaitTakesTheAnswerOfAnOverrideThatAnEditAdds(string load, int edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, Awaited("", "s_loader"), ["runtime-async=on"]);
            var edit = Compile(assets, memory, target, Awaited($"public sealed class Later : Loader {{ {load} }}", "new Later()"), ["runtime-async=on"]);

            Assert.True(edit.Patch is not null, edit.RestartReason);
            Assert.Equal([6, edited], programs.Run(assets.Directory, target, running, [edit.Patch], 5));
        }
    }

    private static string Awaited(string added, string loader) => $$"""
        using System.Threading.Tasks;
        public abstract class Loader { public abstract Task<int> Load(int value); }
        public sealed class First : Loader { public override async Task<int> Load(int value) { await Task.FromResult(0); return value; } }
        {{added}}
        public static class EntryPoint
        {
            private static readonly Loader s_loader = new First();
            public static async Task<int> Deep(int value) { await Task.FromResult(0); return value; }
            private static async Task<int> Work(Loader loader, int value) => await loader.Load(value) + 1;
            private static int Edit(int value) => {{(added.Length == 0 ? "" : "1000 + ")}}Work({{loader}}, value).Result;
            public static int Run(int value) => Edit(value) + Deep(0).Result;
        }
        """;

    private const string Second = "return s_items.MoveNext() ? s_items.Current : 0;";

    private static string Waits(string work, string edit) => Source($"static async Task<int> Work(Task<int> gate, int value) {{ {work} }}", edit);

    private static string Items(string items, string edit) => Source($"static IEnumerable<int> Items() {{ {items} }}", edit);

    private static string Source(string member, string edit) => $$"""
        using System.Collections.Generic;
        using System.Threading.Tasks;
        public static class EntryPoint
        {
            private static int s_sum;
            private static Task<int> s_task;
            private static readonly TaskCompletionSource<int> s_gate = new();
            private static IEnumerator<int> s_items;
            private static Task<int> Same(Task<int> task) => task;
            {{member}}
            public static int Run(int value) => Edit(value) + (Same(null) is null ? 0 : 1);
            private static int Edit(int value) { {{edit}} }
        }
        """;

    private void Check(string name, string before, string after, int? edited, string restarted, params string[] features)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, before, features);
            var edit = Compile(assets, memory, target, after, features);

            Assert.True((edit.Patch is null) == (edited is null), $"{name}: {edit.RestartReason ?? "patched"}");
            if (edit.Patch is null)
                Assert.Contains(restarted, edit.RestartReason, StringComparison.Ordinal);
            else
                Assert.Equal(edited, programs.Run(assets.Directory, target, running, [edit.Patch], 3)[1]);
        }
    }

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source, string[] features)
    {
        var options = new CompilerOptions(assets.CompileSourceWithCompilerAndPdb(Program, source, features), [assets.CoreLib], "EntryPoint", "Run", [],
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

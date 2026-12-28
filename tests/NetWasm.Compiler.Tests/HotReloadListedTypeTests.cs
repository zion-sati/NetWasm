// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Some of CoreLib's methods hold a list of the program's types of a kind, such as every delegate type where a delegate is
// cloned. An edit may bring the next one.
public sealed class HotReloadListedTypeTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadListedTypes";

    public static TheoryData<string, string, string, string, int> Edits { get; } = new()
    {
        // Each delegate gets a second target, which clones it.
        { "delegates", "public delegate int Step(int x);", "int Use(int value) { System.Func<int, int> step = x => x + 1; step += x => x + 2; return step(value); }",
            "int More(int value) { Step step = x => x + 10; step += x => x + 20; return step(value); }", 23 },
        { "enums", "public enum Shade { Light, Dark = 6 }", "int Use(int value) => System.Enum.GetNames<System.DayOfWeek>().Length + (int)System.Enum.Parse<System.DayOfWeek>(\"Monday\");",
            "int More(int value) => System.Enum.GetNames<Shade>().Length + (int)System.Enum.Parse<Shade>(\"Dark\") + Shade.Dark.ToString().Length;", 12 },
        { "arrays", "public struct Spot { public int X; }", "int Use(int value) { System.Array made = System.Array.CreateInstance(typeof(long), 2); made.SetValue(5L, 1); return (int)(long)made.GetValue(1); }",
            "int More(int value) { System.Array made = System.Array.CreateInstance(typeof(Spot), 2); made.SetValue(new Spot { X = value }, 1); return ((Spot)made.GetValue(1)).X; }", 3 },
        { "calls by argument list", "public static class Told { public static int Twice(int x) => x * 2; }",
            "public static int Once(int x) => x; private static int Use(int value) { System.Func<int, int> once = Once; return (int)once.DynamicInvoke(value); }",
            "int More(int value) { System.Func<int, int> twice = Told.Twice; return (int)twice.DynamicInvoke(value); }", 6 },
        { "type initializers", "public static class Late { public static int Made = Make(); private static int Make() { EntryPoint.Seen += 7; return 1; } }",
            "private static class Early { public static int Made = Make(); private static int Make() { Seen += 1; return 1; } } private static int Use(int value) { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Early).TypeHandle); return Seen; }",
            "int More(int value) { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Late).TypeHandle); return Seen; }", 8 },
        { "objects without a constructor's run", "public sealed class Blank { public int X = 9; }", "public sealed class Empty { public int X = 9; } private static int Use(int value) => ((Empty)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Empty))).X;",
            "int More(int value) => ((Blank)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Blank))).X + 1;", 1 },
        { "marshalled structures", "public struct Wire { public int Left; public int Right; }",
            "public struct Bare { public int Only; } private static int Use(int value) => Copied(new Bare { Only = value }).Only; private static T Copied<T>(T value) { var memory = System.Runtime.InteropServices.Marshal.AllocHGlobal(16); System.Runtime.InteropServices.Marshal.StructureToPtr(value, memory, false); var read = System.Runtime.InteropServices.Marshal.PtrToStructure<T>(memory); System.Runtime.InteropServices.Marshal.FreeHGlobal(memory); return read; }",
            "int More(int value) => Copied(new Wire { Left = 1, Right = value }).Right + 1;", 4 },
        { "marshalled classes", "[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] public sealed class Laid { public int Left; public int Right; }",
            "public struct Bare { public int Only; } private static int Use(int value) => Size(new Bare()); private static int Size(object item) => System.Runtime.InteropServices.Marshal.SizeOf(item);",
            "int More(int value) => Size(new Laid());", 8 },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnEditMayBringTheNextTypeOfAList(string name, string added, string used, string uses, int more)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();

            var before = Source("", used, "Use(value)");
            var after = Source($"{added}\n", $"{used}\n    private static {uses}", "Use(value) * 1000 + More(value)");
            var running = Compile(assets, memory, target, before);
            var edit = Compile(assets, memory, target, after);

            Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
            var first = programs.Run(assets.Directory, target, running, [], 3)[0];
            var edited = first * 1000 + more;
            Assert.Equal((name, edited), (name, programs.Run(assets.Directory, target, Compile(assets, new(), target, after), [], 3)[0]));
            Assert.Equal([first, edited], programs.Run(assets.Directory, target, running, [edit.Patch], 3));
        }
    }

    private static string Source(string added, string members, string edit) => $$"""
        {{added}}public static class EntryPoint
        {
            public static int Seen;
            private static {{members}}
            private static int Edit(int value) => {{edit}};
            public static int Run(int value) => Edit(value);
        }
        """.Replace("private static public", "public", StringComparison.Ordinal).Replace("private static private", "private", StringComparison.Ordinal);

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib],
            "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O0)
        { HotReloadAssemblies = [Program], Collector = programs.Collector, IntermediateOutputPath = Program, CompiledUnits = true });
    }
}

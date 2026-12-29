// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A program reads the names of its types from a file once, as it starts or at the first name it reads. The types an edit adds
// are not in it, and read as after a fresh start all the same.
public sealed class HotReloadTypeNameTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadTypeNames";
    private static readonly string Known = "\"\"";

    public static TheoryData<string, string, string, string> Edits { get; } = new()
    {
        { "class", "public sealed class Added { }", "typeof(Added).Name + '|' + typeof(Added).FullName + '|' + new Added()", "Added|Added|Added" },
        { "namespaced struct", "namespace Some.Space { public struct Added { public int X; } }", "typeof(Some.Space.Added).Namespace + '|' + new Some.Space.Added()", "Some.Space|Some.Space.Added" },
        { "nested class", "public class Outer { public sealed class Added { } }", "typeof(Outer.Added).Name + '|' + typeof(Outer.Added).FullName", "Added|Outer+Added" },
        { "generic class", "public sealed class Added<T> { }", "typeof(Added<int>).Name + '|' + typeof(Added<>).Name + '|' + new Added<Known>()", "Added`1|Added`1|Added`1[Known]" },
        { "instantiation", "", "typeof(Generic<Known>).Name + '|' + new Generic<Known>()", "Generic`1|Generic`1[Known]" },
        { "enum", "public enum Added { Light, Dark = 6 }", "typeof(Added).Name + '|' + Added.Dark + '|' + string.Join(\",\", System.Enum.GetNames<Added>())", "Added|Dark|Light,Dark" },
        { "array", "public sealed class Added { }", "typeof(Added[]).Name + '|' + new Added[1][]", "Added[]|Added[][]" },
        { "exception", "public sealed class Added : System.Exception { }", "Thrown(new Added())", "Added|True" },
        { "delegate", "public delegate int Added(int x);", "((Added)(x => x)).GetType().Name", "Added" },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnAddedTypeHasItsName(string name, string added, string uses, string expected)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, Source("", Known));
            var edit = Compile(assets, memory, target, Source(added, uses));

            Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
            Assert.Equal([Hash("Known" + expected)], Run(assets, target, Compile(assets, new(), target, Source(added, uses)), []));
            Assert.Equal([Hash("Known"), Hash("Known" + expected)], Run(assets, target, running, [edit.Patch]));
        }
    }

    // A program may have started from any of the builds and taken the edits since. Taking a type away starts it again, and the
    // edit that brings the type back also brings its name.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EveryEditBringsTheNamesItAdds(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        const string First = "public sealed class First { }";
        const string Both = First + " public sealed class Second { }";
        var builds = new[]
        {
            Source("", Known), Source(First, "new First().ToString()"), Source(Both, "new First().ToString() + new Second()"),
            Source("", Known), Source(Both, "new Second().ToString() + new First()"),
        }.Select(source => Compile(assets, memory, target, source)).ToArray();
        int[] shown = [Hash("Known"), Hash("KnownFirst"), Hash("KnownFirstSecond"), Hash("Known"), Hash("KnownSecondFirst")];

        Assert.Equal([null, null, null, "[HotReloadTypeNames]First is gone", null], builds.Select(static build => build.RestartReason));
        Assert.Equal(shown[..3], Run(assets, target, builds[0], [builds[1].Patch!, builds[2].Patch!]));
        Assert.Equal(shown[1..3], Run(assets, target, builds[1], [builds[2].Patch!]));
        Assert.Equal(shown[3..], Run(assets, target, builds[3], [builds[4].Patch!]));
    }

    // The file names the program's assemblies too, past the numbers the types of edits get.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void NoAddedTypeHasTheNameOfAnAssembly(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        const string Assembly = "(typeof(Known).Assembly == typeof(object).Assembly ? \"?\" : \"\")";
        var running = Compile(assets, memory, target, Source("", Assembly));
        var edit = Compile(assets, memory, target, Source("public class First { } public class Second { } public class Third { } public class Fourth { }",
            Assembly + " + new First() + new Second() + new Third() + new Fourth()"));

        Assert.Null(edit.RestartReason);
        Assert.Equal([Hash("Known"), Hash("KnownFirstSecondThirdFourth")], Run(assets, target, running, [edit.Patch!]));
    }

    // The program reads its file at its first name, here after the edit. The file is of the build it started from, and so is
    // what the program knows of its files.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AProgramThatReadsItsFirstNameAfterTheEditHasThemAll(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, Nameless("value", ""));
        var edit = Compile(assets, memory, target, Nameless("Hash(typeof(Known).Name + typeof(Added).Name)", "public sealed class Added { }"));

        Assert.Null(edit.RestartReason);
        Assert.Equal([Hash("KnownAdded")], Run(assets, target, edit, []));
        Assert.Equal([3, Hash("KnownAdded")], Run(assets, target, running, [edit.Patch!]));

        static string Nameless(string value, string added) => $$"""
            {{added}}
            public sealed class Known { }
            public static class EntryPoint
            {
                private static int Hash(string text)
                {
                    var hash = 7;
                    foreach (var character in text) hash = unchecked(hash * 31 + character) & 0xFFFFFF;
                    return hash;
                }
                public static int Run(int value) => {{value}};
            }
            """;
    }

    // The program had no array type of Known, so its arrays are shared ones (SharedArrays), and it asked for their types before the edit.
    // The edit brings the array types of Known. That of Other stays the object it was.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnArrayFromBeforeTheEditIsOfTheTypeThatTheEditNames(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, Arrays("value"));
        var edit = Compile(assets, memory, target, Arrays("""
            (s_vector.GetType() == typeof(Known[]) ? 1 : 0) + (new Known[1].GetType() == s_vector.GetType() ? 2 : 0) + (s_square.GetType() == typeof(Known[,]) ? 4 : 0) +
                (Array.CreateInstance(typeof(Known), 1).GetType() == typeof(Known[]) ? 8 : 0) + (s_vector is Known[] ? 16 : 0)
            """));

        Assert.Null(edit.RestartReason);
        Assert.Equal([1031], Run(assets, target, edit, []));
        Assert.Equal([1003, 1031], Run(assets, target, running, [edit.Patch!]));

        static string Arrays(string value) => $$"""
            using System;
            public sealed class Known { }
            public sealed class Other { }
            public static class EntryPoint
            {
                private static readonly Array s_vector = Array.CreateInstance(typeof(Known), 1), s_square = Array.CreateInstance(typeof(Known), 1, 1);
                private static readonly Array s_other = Array.CreateInstance(typeof(Other), 1);
                private static readonly Type[] s_types = [s_vector.GetType(), s_square.GetType(), s_other.GetType()];
                private static int Edit(int value) => {{value}};
                public static int Run(int value) => Edit(value) + (s_types[2] == s_other.GetType() ? 1000 : 0);
            }
            """;
    }

    // The program asked for an assembly of a type before the edits, each of which is the first to use another library. The assemblies
    // it had stay the objects they were.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ATypeOfALibraryThatAnEditIsTheFirstToUseHasItsAssembly(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        string[] libraries = [.. "ABCDE".Select(name => assets.CompileSourceWithPortablePdb($"Library{name}", $"public sealed class {name} {{ }}"))];
        var builds = Enumerable.Range(0, libraries.Length + 1).Select(used => Compile(assets, memory, target, Assemblies(used), libraries)).ToArray();
        int[] shown = [.. Enumerable.Range(0, libraries.Length + 1).Select(static used => Hash("True" + "ABCDE"[..used]))];

        Assert.All(builds[1..], static build => Assert.Null(build.RestartReason));
        Assert.Equal(shown[^1..], Run(assets, target, builds[^1], []));
        Assert.Equal(shown, Run(assets, target, builds[0], [.. builds[1..].Select(static build => build.Patch!)]));

        static string Assemblies(int used) => $$"""
            public sealed class Known { }
            public static class EntryPoint
            {
                private static readonly System.Reflection.Assembly s_known = typeof(Known).Assembly;
                private static string Edit() => ""{{string.Concat("ABCDE"[..used].Select(static name => $" + typeof({name}).Assembly.GetName().Name![7..]"))}};
                public static int Run(int value)
                {
                    var hash = 7;
                    foreach (var character in (typeof(Known).Assembly == s_known) + Edit()) hash = unchecked(hash * 31 + character) & 0xFFFFFF;
                    return hash;
                }
            }
            """;
    }

    private int[] Run(TestAssets assets, WasmTarget target, ModuleCompilationResult program, byte[][] patches) =>
        programs.Run(assets.Directory, target, program, patches, 3, $"{Program}.wasm.type-symbols");

    private static int Hash(string text) => text.Aggregate(7, static (hash, character) => unchecked(hash * 31 + character) & 0xFFFFFF);

    private static string Source(string added, string edit) => $$"""
        {{added}}
        public sealed class Known { }
        public sealed class Generic<T> { public override string ToString() => base.ToString() ?? ""; }
        public static class EntryPoint
        {
            private static string Edit() => {{edit}};
            private static string Thrown(System.Exception thrown)
            {
                try { throw thrown; }
                catch (System.Exception caught) { return caught.GetType().Name + '|' + caught.ToString().StartsWith("Added"); }
            }
            public static int Run(int value)
            {
                var hash = 7;
                foreach (var character in typeof(Known).Name + Edit()) hash = unchecked(hash * 31 + character) & 0xFFFFFF;
                return hash;
            }
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source, params string[] libraries)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(Program, source, references: libraries), [assets.CoreLib, .. libraries],
            "EntryPoint", "Run", [new("run", "EntryPoint", "Run")], Target: target, Optimization: FinalWasmOptimization.O0, EmitTypeNames: true,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
        { HotReloadAssemblies = [Program], Collector = programs.Collector, IntermediateOutputPath = Program, CompiledUnits = true });
    }
}

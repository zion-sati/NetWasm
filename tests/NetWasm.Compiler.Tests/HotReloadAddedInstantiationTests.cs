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

// An edit's own types with interfaces of their own, and instantiations that the program does not have.
public sealed class HotReloadAddedInstantiationTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadAddedInstantiations";
    private const string Names = $"{Program}.wasm.type-symbols";
    private readonly WholeCompileRecorder _wholeCompiles = new();

    public static TheoryData<WasmTarget, string, string, string> Edits { get; } = Rows(
        ("records", "public record One(int Side); public record Shape(int Side); public sealed record Square(int Side, int Depth) : Shape(Side);",
            // By its own type, through its interface and as its base.
            ["new One(value).Equals(new One(3)) ? new One(value).ToString().Length : 1", "Same<One>(new One(value), new One(3))", "new Square(value, 2) == new Square(3, 2) ? 5 : 1"]),
        ("interfaces and instantiations", """
            public interface IAdded { int Side(); } public sealed class Added : IAdded { public int Side() => 7; }
            public sealed class Item { public int Side; } public sealed class Child : Box<Child> { public int Side = 4; public override int Held() => 13; }
            public interface IHold<T> { T Held(); } public sealed class Holder : IHold<Item> { public Item Held() => new Item { Side = 6 }; }
            """,
            ["((IAdded)new Added()).Side()", "new Box<Item> { Value = new Item { Side = value } }.Value.Side", "new Box<string> { Value = \"text\" }.Value.Length",
                "new Child { Value = new Child() }.Value.Side", "((IHold<Item>)new Holder()).Held().Side",
                // The program calls these methods of whatever it is given.
                "Held(new Box<Item>())", "Held(new Child())"]),
        // Of an object that the program made before the edit too: by variance, and as an interface of its that no code named.
        ("conversions", "public sealed class Item { } public sealed class Added : System.IComparable<Added> { public int CompareTo(Added other) => 9; }",
            ["((System.IComparable<Added>)new Added()).CompareTo(null)", "((ITake<Item>)s_taker).Take(new Item())", "s_taker is System.IComparable<Item> ? 1 : 2",
                "((System.IComparable<long>)s_taker).CompareTo(3L)"]));

    [Theory]
    [MemberData(nameof(Edits))]
    public void IsServedFromTheLastCompile(WasmTarget target, string name, string type, string asked) =>
        Follow(target, name, "last, last", Source("", "0"), Source(type, asked), Source(type, $"100 + ({asked})"));

    // What the program asks of its types, it can ask of those an edit adds.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnswersWhatTheProgramAsks(WasmTarget target)
    {
        const string Asks = " + Ask(typeof(Known)) + Ask(typeof(Box<int>)) + Ask(typeof(Taker)) + typeof(Box<int>).FullName.Length + typeof(Box<int>).ToString().Length";
        const string Types = "public record One(int Side); public sealed class Item { } public interface IAdded { int Side(); } public sealed class Added : IAdded { public int Side() => 7; }";
        var asked = Together("Ask(typeof(One))", "Ask(typeof(Box<Item>))", "typeof(Box<Item>).FullName.Length", "typeof(Box<Item>).ToString().Length", "Ask(typeof(IAdded))",
            "Ask(typeof(Added))", "typeof(ITake<Item>).IsAssignableFrom(typeof(Taker)) ? typeof(Taker).GetInterfaces().Length : 0");

        Follow(target, "questions", "last, last", Source("", "0", Asks), Source(Types, asked, Asks), Source(Types, $"100 + ({asked})", Asks));
    }

    // The second edit knows of the first one's types what it knows of the program's.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnEditUsesTheTypesOfTheOneBefore(WasmTarget target)
    {
        const string First = "public class Added { public int Side = 5; }";
        const string Second = First + "public sealed class More : Added, ITake<Added> { public int Take(Added value) => value.Side; }";

        Follow(target, "a type of the edit before", "last, last, last", Source("", "0"), Source(First, "((ITake<Added>)s_taker).Take(new Added())"),
            Source(Second, "((ITake<Added>)new More()).Take(new Added()) * 10 + ((ITake<Added>)s_taker).Take(new More())"),
            Source(Second, "((ITake<More>)(object)new More()).Take(new More()) * 10 + new Box<More> { Value = new More() }.Value.Side"));
    }

    private void Follow(WasmTarget target, string name, string served, params string[] versions)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, versions[0]);
        List<byte[]> patches = [];
        List<int> fresh = [programs.Run(assets.Directory, target, running, [], 3, Names)[0]];
        List<string> outcomes = [], restarts = [];
        foreach (var version in versions.Skip(1))
        {
            var edit = Compile(assets, memory, target, version);
            outcomes.Add(edit.Patch is null ? "restart" : edit.PatchedLastCompile ? "last" : "whole");
            var started = programs.Run(assets.Directory, target, Compile(assets, new(), target, version), [], 3, Names)[0];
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

        Assert.Equal(fresh, programs.Run(assets.Directory, target, running, patches, 3, Names));
        Assert.True(served == string.Join(", ", outcomes), $"{name}: {string.Join(", ", outcomes)}; {string.Join("", _wholeCompiles.Declined.Select(static declined => declined.Account))}{string.Join("; ", restarts)}");
    }

    private static TheoryData<WasmTarget, string, string, string> Rows(params (string Name, string Type, string[] Asked)[] edits)
    {
        var rows = new TheoryData<WasmTarget, string, string, string>();
        foreach (var (name, type, asked) in edits)
        {
            rows.Add(WasmTarget.Wasm32, name, type, Together(asked));
            rows.Add(WasmTarget.Wasm64, name, type, Together(asked));
        }

        return rows;
    }

    // One number in which each of them counts.
    private static string Together(params string[] asked) => asked.Aggregate("0", static (all, next) => $"({all}) * 31 + ({next})");

    private static string Source(string type, string asked, string always = "") => $$"""
        {{type}}
        public interface ITake<in T> { int Take(T value); }
        public sealed class Taker : ITake<object>, System.IComparable<long> { public int Take(object value) => value is null ? 1 : 8; public int CompareTo(long other) => (int)other + 1; }
        public interface IHeld { int Held(); }
        public class Box<T> : IHeld { public T Value; public virtual int Held() => Value is null ? 3 : 5; public override int GetHashCode() => typeof(T).IsValueType ? 7 : 11; }
        public record Known(int Side, string Name);
        public static class EntryPoint
        {
            private static readonly object s_taker = new Taker();
            private static int Ask(System.Type type) => type.GetInterfaces().Length * 100 + type.GetGenericArguments().Length * 10 +
                (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Box<>) ? 1 : 0) + type.Name.Length;
            private static int Held(IHeld held) => held.Held() * 100 + held.GetHashCode();
            private static int Same<T>(System.IEquatable<T> one, T other) => one.Equals(other) ? 6 : 1;
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + ((ITake<object>)s_taker).Take(s_taker) + new Box<int> { Value = 1 }.Value + Held(new Box<int>()) + Text(new Known(value, "it")){{always}};
            private static int Text(Known known) => known == new Known(4, "it") ? 0 : known.ToString().Length + known.GetHashCode() % 1;
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory)
            .Replace(ServiceDescriptor.Singleton<IWholeCompileReporter>(_wholeCompiles)).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib],
            "EntryPoint", "Run", [new("run", "EntryPoint", "Run")], Target: target, Optimization: FinalWasmOptimization.O0, EmitTypeNames: true,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
        { HotReloadAssemblies = [Program], Collector = programs.Collector, IntermediateOutputPath = Program, CompiledUnits = true });
    }
}

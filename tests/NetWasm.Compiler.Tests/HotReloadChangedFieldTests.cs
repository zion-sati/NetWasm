// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Fields the running program has that an edit gives another type or place, and structs in them that it gives another shape. No value
// or object from before the edit fits, so the app starts again, as on desktop .NET. Edits in between may take the reads of the field
// away and bring them back.
public sealed class HotReloadChangedFieldTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadChangedFieldProgram";
    private const string Same = "return value;";

    public static TheoryData<string, string, string, string, string, int> Changes { get; } = new()
    {
        { "a static field of another type", "public static class Plain { public static int Count = 3; }", "return ++Plain.Count;",
            "public static class Plain { public static long Count = 30000000000; }", "return (int)(Plain.Count / 10000000);", 3000 },
        { "a static field of another type beside another", "public static class Plain { public static int Old = 1; public static int Count = 3; }", "return ++Plain.Count + Plain.Old;",
            "public static class Plain { public static int Old = 1; public static long Count = 30000000000; }", "return (int)(Plain.Count / 10000000) + Plain.Old;", 3001 },
        { "a static field of another type without a value", "public static class Plain { public static int Count; }", "return Plain.Count = 7;",
            "public static class Plain { public static long Count; }", "return (int)Plain.Count + 100;", 100 },
        { "a static field of a generic class", "public static class Box<T> { public static int Count = 3; }", "return ++Box<int>.Count;",
            "public static class Box<T> { public static long Count = 30000000000; }", "return (int)(Box<int>.Count / 10000000);", 3000 },
        { "a constant that becomes a static field", "public static class Plain { public static int Old = 1; public const int Max = 3; }", "return Plain.Old + Plain.Max;",
            "public static class Plain { public static int Old = 1; public static int Max = 4; }", "return Plain.Old * 10 + Plain.Max;", 14 },
        { "a static field that becomes a constant", "public static class Plain { public static int Max = 3; }", "return ++Plain.Max;",
            "public static class Plain { public const int Max = 5; }", "return Plain.Max;", 5 },
        { "a static field that becomes read-only", "public static class Plain { public static int Count = 3; }", "return ++Plain.Count;",
            "public static class Plain { public static readonly int Count = 5; }", "return Plain.Count;", 5 },
        { "a static field that becomes one of a thread", "public static class Plain { public static int Count = 3; }", "return ++Plain.Count;",
            "public static class Plain { [ThreadStatic] public static int Count = 3; }", "return Plain.Count;", 3 },
        { "an instance field that becomes a static one", "public class Made { public static int Old = 1; public int Count = 3; }", "return Made.Old + new Made().Count;",
            "public class Made { public static int Old = 1; public static int Count = 4; }", "return Made.Old * 10 + Made.Count;", 14 },
        { "a static field that becomes an instance one", "public class Made { public static int Count = 3; }", "Kept = new Made(); return ++Made.Count;",
            "public class Made { public int Count = 4; }", "return ((Made)(Kept ?? new Made())).Count;", 4 },
        { "an instance field of another type", "public class Made { public int Count = 3; }", "Kept = new Made(); return ((Made)Kept).Count;",
            "public class Made { public long Count = 30000000000; }", "return (int)(((Made)(Kept ?? new Made())).Count / 10000000);", 3000 },
        { "an instance field of another type of the same size", "public class Made { public int Count = 3; }", "Kept = new Made(); return ((Made)Kept).Count;",
            "public class Made { public float Count = 8; }", "return (int)((Made)(Kept ?? new Made())).Count;", 8 },
        { "a struct in a static field", "public struct Part { public int Own; } public static class Plain { public static Part Part; }", "Plain.Part.Own = 7; return Plain.Part.Own;",
            "public struct Part { public long More; public int Own; } public static class Plain { public static Part Part; }", "return Plain.Part.Own + (int)Plain.Part.More + 100;", 100 },
        { "a struct in an object", "public struct Part { public int Own; } public class Made { public Part Part; public int After = 5; }", "Kept = new Made { Part = new() { Own = 7 } }; return 1;",
            "public struct Part { public long More; public int Own; } public class Made { public Part Part; public int After = 5; }",
            "var made = (Made)(Kept ?? new Made()); return made.Part.Own * 100 + (int)made.Part.More + made.After;", 5 },
        { "a boxed struct", "public struct Part { public int Own; }", "Kept = new Part { Own = 7 }; return 1;",
            "public struct Part { public long More; public int Own; }", "var part = (Part)(Kept ?? new Part()); return part.Own + (int)part.More + 100;", 100 },
        { "a struct in an array", "public struct Part { public int Own; }", "Kept = new Part[] { new() { Own = 7 }, new() { Own = 8 } }; return 1;",
            "public struct Part { public long More; public int Own; }", "var parts = (Part[])(Kept ?? new Part[2]); return parts[1].Own + (int)parts[1].More + 100;", 100 },
        { "a struct in a list", "public struct Part { public int Own; }", "Kept = new List<Part> { new() { Own = 7 }, new() { Own = 8 } }; return 1;",
            "public struct Part { public long More; public int Own; }", "var parts = (List<Part>)(Kept ?? new List<Part> { new(), new() }); return parts[1].Own + (int)parts[1].More + 100;", 100 },
        { "the size of an enum", "public enum Kind { One = 1, Two = 2 } public static class Plain { public static Kind Kind; public static int After = 1; }",
            "Plain.Kind = Kind.Two; Kept = Kind.Two; return (int)Plain.Kind;",
            "public enum Kind : long { One = 1, Two = 2 } public static class Plain { public static Kind Kind; public static int After = 1; }",
            "return (int)Plain.Kind + (int)(Kind)(Kept ?? Kind.One);", 1 },
    };

    // How the edits come: the change and its read at once; the read gone before the change; the change while nothing reads it.
    [Theory]
    [MemberData(nameof(Changes))]
    public void StartsTheAppAgain(string name, string types, string edit, string changedTypes, string changedEdit, int expected)
    {
        (string Types, string Edit)[][] ways =
        [
            [(types, edit), (changedTypes, changedEdit)],
            [(types, edit), (types, Same), (changedTypes, changedEdit)],
            [(types, edit), (types, Same), (changedTypes, Same), (changedTypes, changedEdit)],
        ];
        var shown = new List<string>();
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            foreach (var (versions, way) in ways.Select(static (versions, way) => (versions, way)))
            {
                using var assets = TestAssets.Create();
                var memory = new UnitStoreMemory();
                var running = Compile(assets, memory, target, Source(versions[0]));
                var (patches, restarts) = (new List<byte[]>(), new List<string>());
                foreach (var version in versions.Skip(1))
                {
                    var build = Compile(assets, memory, target, Source(version));
                    if (build.Patch is not null)
                    {
                        patches.Add(build.Patch);
                        continue;
                    }
                    restarts.Add(build.RestartReason!);
                    (running, patches) = (build, []);
                }
                shown.Add($"{target} way {way}: {programs.Run(assets.Directory, target, running, patches, 3)[^1]} restarts {string.Join("; ", restarts)}");
            }
        }

        Assert.All(shown, line => Assert.True(line.Contains($": {expected} restarts ") && !line.EndsWith("restarts ", System.StringComparison.Ordinal), $"{name}, expected {expected}\n{string.Join('\n', shown)}"));
    }

    // The C# compiler keeps a lambda or a method group in a static field that it names by its place, whatever its delegate type is.
    [Theory]
    [InlineData("Func<int, int> f = x => x + 1; return f(value);", "Func<int, long> f = x => x + 20; return (int)f(value);", 4, 23)]
    [InlineData("Func<int, int> f = Twice; return f(value);", "Converter<int, int> f = Twice; return f(value) + 1;", 6, 7)]
    public void ACachedDelegateOfAnotherTypeKeepsTheState(string edit, string changed, int before, int after)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            const string Types = "public static class Others { public static Func<int, long> Long = x => x; public static Converter<int, int> Same = x => x; }";
            var running = Compile(assets, memory, target, Source((Types, edit)));
            var build = Compile(assets, memory, target, Source((Types, changed)));

            Assert.True(build.Patch is not null, build.RestartReason);
            Assert.Equal([before, after], programs.Run(assets.Directory, target, running, [build.Patch!], 3));
        }
    }

    private static string Source((string Types, string Edit) version) => $$"""
        using System;
        using System.Collections.Generic;
        {{version.Types}}
        public static class EntryPoint
        {
            public static object Kept;
            public static int Run(int value) => Edit(value);
            private static int Edit(int value) { {{version.Edit}} }
            private static int Twice(int value) => value * 2;
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        var options = new CompilerOptions(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib], "EntryPoint", "Run", [],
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

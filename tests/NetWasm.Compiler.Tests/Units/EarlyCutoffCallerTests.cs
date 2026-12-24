// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Units;

// An edit of a method whose callers' code was made from what its body said: the compile that follows makes them again, as a
// clean compile does.
public sealed class EarlyCutoffCallerTests
{
    private const string Program = "CallerProgram";

    private const string Types = "static int Of<T>() => Is(typeof(T), typeof(int)) ? 1 : 2; static int With(object o) => Is(o.GetType(), typeof(int)) ? 1 : 2; static bool Is(Type a, Type b) => ";
    private const string Constructor = "static class Limits { public static object Owner; public static readonly int Most; static Limits() { Most = ";

    [Theory]
    [InlineData("a stub gets its value", "static int Parse(int v) => throw new InvalidOperationException();", "static int Parse(int v) => v < 0 ? throw new InvalidOperationException() : v;", "return Parse(value);")]
    [InlineData("a comparison of types known and unknown", Types + "a == b;", Types + "!(a == b);", "return Of<int>() * 10 + With(value);")]
    [InlineData("a constant of a written constructor", Constructor + "5; Owner = new object(); } }", Constructor + "6; Owner = new object(); } }", "return Limits.Most + (Limits.Owner is null ? 1 : 0);")]
    [InlineData("a call of a field nothing writes", "static bool s_on; static readonly Func<bool, int> s_mode = Mode; static int Mode(bool on) => on ? 1 : 5;", "static bool s_on; static readonly Func<bool, int> s_mode = Mode; static int Mode(bool on) => on ? 1 : 6;", "return Mode(s_on) + s_mode(value == 3);")]
    [InlineData("a stub gets its code", "static int Parse(int v) => throw new InvalidOperationException();", "static int Parse(int v) { if (v < 0) throw new InvalidOperationException(); return v; }", "try { return Parse(value); } catch (InvalidOperationException) { return 1; }")]
    [InlineData("a method throws in the end", "static int Parse(int v) { if (v < 0) throw new InvalidOperationException(); return v; }", "static int Parse(int v) { if (v < 0) throw new InvalidOperationException(); throw new InvalidOperationException(); }", "try { return Parse(value); } catch (InvalidOperationException) { return 1; }")]
    [InlineData("a constant field of a constructor that does more", "static class Limits { public static readonly int Most = 5; public static object Owner = new object(); }", "static class Limits { public static readonly int Most = 6; public static object Owner = new object(); }", "return Limits.Most + (Limits.Owner is null ? 1 : 0);")]
    [InlineData("a constant field", "static class Limits { public static readonly int Most = 5; }", "static class Limits { public static readonly int Most = 6; }", "return Limits.Most;")]
    [InlineData("a comparison of types", "static bool Same(Type a, Type b) => a == b; static int Test<T>() => Same(typeof(T), typeof(int)) ? 1 : 2; static readonly Func<Type, Type, bool> s_same = Same;", "static bool Same(Type a, Type b) => !(a == b); static int Test<T>() => Same(typeof(T), typeof(int)) ? 1 : 2; static readonly Func<Type, Type, bool> s_same = Same;", "return Test<int>() + (s_same(typeof(int), typeof(string)) ? 10 : 20);")]
    [InlineData("a constant string", "static string Name() => \"one\";", "static string Name() => \"other\";", "return Name().Length;")]
    [InlineData("a constant string of a method that stays", "static readonly Func<string> s_name = Name; static string Name() => \"one\";", "static readonly Func<string> s_name = Name; static string Name() => \"other\";", "return Name().Length * 10 + s_name().Length;")]
    [InlineData("a call that formats", "static string Show(string format, object a, object b) => string.Format(format, a, b);", "static string Show(string format, object a, object b) => string.Format(format, b, a);", "return Show(\"{0}\", \"x\", \"long\").Length;")]
    public void AnEditIsWhatACleanCompileMakesOfIt(string name, string before, string after, string calls)
    {
        // A Debug build records each method's source lines, which decline some edits.
        foreach (var stackTrace in new[] { false, true })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            Compile(assets, memory, Source(before, calls), stackTrace);

            var edited = Compile(assets, memory, Source(after, calls), stackTrace);

            var clean = Compile(assets, new UnitStoreMemory(), Source(after, calls), stackTrace);
            Assert.True(edited.ApplicationModule.AsSpan().SequenceEqual(clean.ApplicationModule), $"{name}, {stackTrace}: {memory.InputReport(Program)}");
        }
    }

    // An edit its callers cannot see still compiles that method alone.
    [Theory]
    [InlineData("static int Next(int v) => v + 1;", "static int Next(int v) => v + 2;", "return Next(value);")]
    [InlineData("static string Rest(string a) => a.Substring(0);", "static string Rest(string a) => a.Substring(1);", "return Rest(\"ab\").Length;")]
    [InlineData("static int s_count; static int Count(int by) => s_count += by;", "static int s_count; static int Count(int by) => s_count += by * 2;", "return Count(1) + Count(value);")]
    [InlineData("static bool Same(object a, object b) => a.Equals(b);", "static bool Same(object a, object b) => !a.Equals(b);", "return Same(value, 1) ? 1 : 2;")]
    public void AnEditItsCallersCannotSeeIsServed(string before, string after, string calls)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, Source(before, calls), stackTrace: false);

        Compile(assets, memory, Source(after, calls), stackTrace: false);

        var report = memory.InputReport(Program);
        Assert.True(report?.Contains("early cutoff: patched 1 of the last compile's functions", StringComparison.Ordinal), report);
    }

    private static string Source(string members, string calls) => $$"""
        using System;
        public static class EntryPoint
        {
            {{members}}
            public static int Run(int value) => Edit(value);
            private static int Edit(int value) { {{calls}} }
        }
        """;

    private static ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, string source, bool stackTrace)
    {
        var options = new CompilerOptions(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O0)
        {
            IntermediateOutputPath = Program,
            CompiledUnits = true,
            EmitStackTrace = stackTrace,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using Xunit;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

/// <summary>An edit of a method with <c>catch ... when</c> patches the page. A call of the method that began before still has the filters it had.</summary>
public sealed class HotReloadExceptionFilterTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadExceptionFilters";
    private const string NoFilter = "private static int Edit(int value) => value;";

    private readonly HotReloadEditFollower _edits = new(programs, Program);

    public static TheoryData<string, string, string> Edited { get; } = new()
    {
        { "Condition", "try { return Throw(value); } catch (Stopped one) when (one.Code > 5) { return 1; } catch (Stopped) { return 2; }", "try { return Throw(value); } catch (Stopped one) when (one.Code > 1) { return 1; } catch (Stopped) { return 2; }" },
        { "Handler", "try { return Throw(value); } catch (Stopped one) when (one.Code > 1) { return one.Code; }", "try { return Throw(value); } catch (Stopped one) when (one.Code > 1) { return one.Code + 100; }" },
        { "Local", "var limit = value; try { return Throw(value); } catch (Exception one) when (one is Stopped && limit == value) { return limit; }", "long first = 5; var limit = value; try { return Throw(value); } catch (Exception one) when (one is Stopped && limit == value && first == 5) { return limit + (int)first; }" },
        { "Added", "try { return Throw(value); } catch (Stopped) { return 2; }", "try { return Throw(value); } catch (Stopped one) when (one.Code == value) { return 3; }" },
        { "Removed", "try { return Throw(value); } catch (Stopped one) when (one.Code == value) { return 3; }", "try { return Throw(value); } catch (Stopped) { return 2; }" },
        { "Another", "try { return Throw(value); } catch (Stopped one) when (one.Code == 0) { return 3; } catch (Stopped) { return 4; }", "try { return Throw(value); } catch (Stopped one) when (one.Code == 0) { return 3; } catch (Exception one) when (one.Message.Length > 0) { return 4; } finally { s_seen++; }" },
        { "Nested", "try { try { return Throw(value); } catch (Stopped one) when (one.Code == 0) { return 3; } } catch (Exception one) when (Seen(one)) { return 4; }", "try { try { return Throw(value); } catch (Stopped one) when (one.Code == 0 | Seen(one)) { throw; } } catch (Exception one) when (Seen(one)) { return 5 + s_seen; }" },
        { "Throws", "try { return Throw(value); } catch (Stopped one) when (one.Code == 0) { return 3; } catch (Stopped) { return 4; }", "try { return Throw(value); } catch (Stopped one) when (Throw(value) == 0) { return 3; } catch (Stopped) { return 5; }" },
        { "Lambda", "Func<int, int> run = given => { try { return Throw(given); } catch (Stopped one) when (one.Code == value) { return 6; } }; return run(value);", "Func<int, int> run = given => { try { return Throw(given); } catch (Stopped one) when (one.Code == value && given == value) { return 7; } }; return run(value);" },
        { "Static lambda", "Func<int, int> run = static given => { try { return Throw(given); } catch (Stopped one) when (one.Code == given) { return 6; } }; return run(value);", "Func<int, int> run = static given => { try { return Throw(given); } catch (Stopped one) when (one.Code == given) { return given + 6; } }; return run(value);" },
    };

    [Theory]
    [MemberData(nameof(Edited))]
    public void AnEditedMethodIsServed(string name, string before, string after)
    {
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64])
            _edits.Follow(target, name, "last, last, last", Source(Method(before)), Source(Method(after)), Source(Method(before)), Source(Method($"s_seen += 0; {after}")));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheFirstFilterOfTheProgramIsServed(WasmTarget target) =>
        _edits.Follow(target, "First", "last, last", Source(NoFilter), Source(Method("try { return Throw(value); } catch (Stopped one) when (one.Code == value) { return 3; }")), Source(NoFilter));

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EachInstantiationHasItsOwn(WasmTarget target) =>
        _edits.Follow(target, "Generic", "last, last", Source(Generic("one.Code > 5")), Source(Generic("one.Code == value && given is int")), Source(Generic("one.Code > 5")));

    // No other method asks what these do, so the last compile has the answers from the method with the filter alone.
    [Theory]
    [InlineData("a number in stack traces", "return value;", "")]
    [InlineData("a generic method", "return Same<short>((short)value);", "private static T Same<T>(T one) => one;")]
    [InlineData("a struct", "var pair = new Pair { First = value, Second = 2 }; return pair.First + (int)pair.Second;", "private struct Pair { public int First; public long Second; }")]
    [InlineData("a static field", "return s_own += value;", "private static int s_own;")]
    [InlineData("a type test", "object one = value > 5 ? new Own() : new Version(1, 2); return one is Own ? 1 : 2;", "private sealed class Own;")]
    [InlineData("a call by interface", "IOwn one = value > 5 ? new Left() : new Right(); return one.Get();", "private interface IOwn { int Get(); } private sealed class Left : IOwn { public int Get() => 1; } private sealed class Right : IOwn { public int Get() => 2; }")]
    [InlineData("a virtual call", "Base one = value > 5 ? new Base() : new Derived(); return one.Get();", "private class Base { public virtual int Get() => 1; } private sealed class Derived : Base { public override int Get() => 2; }")]
    [InlineData("a delegate", "Func<int, long> one = Twice; return (int)one(value);", "private static long Twice(int one) => one * 2L;")]
    [InlineData("a reference", "var own = value; Change(ref own); return own;", "private static void Change(ref int one) => one++;")]
    [InlineData("an array", "var own = new ushort[] { 1, 2, (ushort)value }; return own[2] + own.Length;", "")]
    [InlineData("a boxed value", "object one = (sbyte)value; return (sbyte)one;", "")]
    [InlineData("a static constructor", "return Late.Value;", "private static class Late { public static readonly int Value = Environment.ProcessorCount > 0 ? 7 : 8; }")]
    public void WhatOnlyItAsksIsAnswered(string name, string asks, string members)
    {
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64]) _edits.Follow(target, name, "last, last", Asking("==", asks, members), Asking(">=", asks, members), Asking("==", asks, members));
    }

    private static string Asking(string compares, string asks, string members) => Source(
        $"private static int Edit(int value) {{ try {{ Throw(value); {asks} }} catch (Stopped one) when (one.Code {compares} value) {{ return 3; }} }} {members}");

    // A patch reaches the program in the middle of the call, before the exception is thrown.
    [Theory]
    [InlineData("the filter calls edited code", "try { Pause(); return Throw(value); } catch (Stopped one) when (Asked(one)) { return 10; }", "return 1;",
        "try { Pause(); return Throw(value); } catch (Stopped one) when (false) { return 20; } catch (Stopped) { return 30; }", "return 0;", 0, 30)]
    [InlineData("the filter passes", "try { Pause(); return Throw(value); } catch (Stopped one) when (one.Code == value) { return 10; }", "return 1;",
        "try { Pause(); return Throw(value); } catch (Stopped one) when (one.Code != value) { return 20; } catch (Stopped) { return 30; }", "return 2;", 10, 30)]
    [InlineData("the handler throws again", "try { try { Pause(); return Throw(value); } catch (Stopped one) when (one.Code == value) { s_seen = 5; throw; } } catch (Stopped one) when (s_seen == 5) { return 40; }", "return 1;",
        "try { try { Pause(); return Throw(value); } catch (Stopped one) when (one.Code == value) { s_seen = 6; throw; } } catch (Stopped one) when (s_seen == 6) { return 50; }", "return 2;", 40, 50)]
    public void ACallThatWaitsKeepsItsFilters(string name, string before, string askedBefore, string after, string askedAfter, int waiting, int last)
    {
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64])
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, Source(Method(before), askedBefore));
            var edits = new[] { Source(Method(after), askedAfter), Source(Method($"s_seen += 0; {after}"), askedAfter) }.Select(version => Compile(assets, memory, target, version)).ToArray();
            Assert.All(edits, edit => Assert.True(edit.PatchedLastCompile, $"{name}, {target}: compiled whole"));

            Assert.Equal([10 + (waiting == 40 ? 30 : 0), waiting == 0 ? 9 : waiting, last], programs.Run(assets.Directory, target, running, [.. edits.Select(static edit => edit.Patch!)], 3, patchesWhileRunning: true));
        }
    }

    // The full compile has no such filter, so the undo adds it again. That one is for the first dictionary with such values.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnUndoAfterAFullCompileHasItsFilterAgain(WasmTarget target)
    {
        const string Filtered = "try { return Throw(value); } catch (Stopped one) when (one.Code == value) { return 3; }", First = "s_seen += new System.Collections.Generic.Dictionary<long, Stopped>().Count; return 1;";
        _edits.Follow(target, "Undone", "whole, last", Source(Method(Filtered)), Source(NoFilter, First), Source(Method(Filtered), First));
    }

    // The method is what it was, and so are its filters: no function is added.
    [Fact]
    public void AnEditThatIsUndoneHasItsOldFilters()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var first = Source(Method("try { return Throw(value); } catch (Stopped one) when (one.Code == value) { return 1; }"));
        var second = Source(Method("try { return Throw(value); } catch (Stopped one) when (one.Code != value) { return 1; }"));
        var sizes = new[] { first, second, first, second, first }.Select(version => Compile(assets, memory, WasmTarget.Wasm32, version).ApplicationModule.Length).ToArray();

        // The first time it gets the table that names its filters.
        Assert.Equal([sizes[2], sizes[2]], sizes[3..]);
    }

    private static string Method(string body) => $"private static int Edit(int value) {{ {body} }}";

    private static string Generic(string condition) => $$"""
        private static int Edit(int value) => Of(value, value) * 100 + Of(value, "text");
                private static int Of<T>(int value, T given) { try { return Throw(value); } catch (Stopped one) when ({{condition}}) { return typeof(T) == typeof(int) ? 1 : 2; } catch (Stopped) { return 3; } }
        """;

    private static string Source(string method, string asked = "return 1;") => $$"""
        using System;

        public sealed class Stopped(int code) : Exception("stopped") { public int Code { get; } = code; }

        public static class EntryPoint
        {
            private static int s_seen;

            {{method}}
            private static bool Asked(Stopped one) => Answer(one) == 1;
            private static int Answer(Stopped one) { {{asked}} }
            private static bool Seen(object one) => ++s_seen > 0 && one is Exception && one is Stopped;
            private static int Throw(int value) => value == 3 ? throw new Stopped(value) : value;
            private static void Pause() => s_seen += (int)(Environment.TickCount64 & 0);

            public static int Run(int value)
            {
                s_seen = 0;
                try { return Edit(value) + (Asked(new Stopped(1)) | Seen(new Stopped(2)) ? 0 : 1); }
                catch (Stopped) { return 9; }
                catch (Exception) { return 8; }
            }
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib],
            "EntryPoint", "Run", [new("run", "EntryPoint", "Run")], Target: target, Optimization: FinalWasmOptimization.O0, EmitTypeNames: true, EmitStackTrace: true,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
        { HotReloadAssemblies = [Program], Collector = programs.Collector, IntermediateOutputPath = Program, CompiledUnits = true });
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// One case of the type switch fold's soundness corpus: a program whose Resolve(Type t) compares t with typeof of three
// types, each arm calling its own method (ArmA, ArmB, ArmC), and whose Run makes a Type object in one way. Each case is
// its own module. The fold must answer as desktop does, and keep exactly the arms whose type the program can make.
internal sealed record TypeSwitchFoldCase(string Id, string Run, params string[] KeptArms)
{
    public string Declarations { get; init; } = "public class A { }\npublic sealed class B { }\npublic sealed class C { }";

    public string Members { get; init; } = "";

    public string ArmA { get; init; } = "s_kept = new PayloadA(); return 11;";

    public string Resolve { get; init; } = """
        if (t == typeof(A)) return ArmA();
        if (t == typeof(B)) return ArmB();
        if (t == typeof(C)) return ArmC();
        return -1;
        """;

    public string Usings { get; init; } = "";

    public bool AllowUnsafe { get; init; }

    // Whether the program loads its type names, which looking a type up by name needs and a host with files provides.
    public bool LoadsTypeNames { get; init; }
}

internal static class TypeSwitchFoldCorpus
{
    internal static readonly FinalWasmOptimization[] Levels =
        [FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.Oz, FinalWasmOptimization.O3];

    internal static TheoryData<string, FinalWasmOptimization> Rows(IEnumerable<TypeSwitchFoldCase> cases)
    {
        var rows = new TheoryData<string, FinalWasmOptimization>();
        foreach (var testCase in cases)
        {
            foreach (var level in Levels) rows.Add(testCase.Id, level);
        }
        return rows;
    }

    internal static string Namespace(TypeSwitchFoldCase testCase) => "NetWasm.Correctness.TypeSwitchFold." + testCase.Id;

    internal static CorpusFixture Fixture(TypeSwitchFoldCase testCase, FinalWasmOptimization optimization) => new(
        "TypeSwitchFold" + testCase.Id + optimization,
        Namespace(testCase),
        Source(testCase),
        [0, 1])
    {
        Optimization = optimization,
        AllowUnsafe = testCase.AllowUnsafe,
        ExecuteWasm64 = false,
        ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
    };

    // The arms the compiled program keeps, as ArmA, ArmB and ArmC; and each closure build's fold census (event 4009) when
    // a log is given.
    internal static void AssertKeptArms(TypeSwitchFoldCase testCase, FinalWasmOptimization optimization,
        string? diagnosticLog = null)
    {
        using var assets = TestAssets.Create();
        var assembly = testCase.AllowUnsafe
            ? assets.CompileOptimizedUnsafeSource("TypeSwitchFold" + testCase.Id, Source(testCase))
            : assets.CompileOptimizedSource("TypeSwitchFold" + testCase.Id, Source(testCase));
        var entry = Namespace(testCase) + ".EntryPoint";
        var options = new CompilerOptions(
            assembly, [assets.CoreLib], entry, "Run", [], Optimization: optimization, DiagnosticLogPath: diagnosticLog);
        var result = NetWasmCompiler.Compile(testCase.LoadsTypeNames
            ? options with
            {
                Exports = [new("run", entry, "Run")],
                EmitTypeNames = true,
                WitPath = Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
                WitWorld = "netwasm:platform/platform@1.0.0",
            }
            : options);

        Assert.Equal(
            testCase.KeptArms.Order(StringComparer.Ordinal),
            result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
                .Where(body => body.Method.DeclaringType.FullName == entry &&
                    body.Method.Definition.Name.StartsWith("Arm", StringComparison.Ordinal))
                .Select(body => body.Method.Definition.Name)
                .Distinct()
                .Order(StringComparer.Ordinal));
    }

    // The type switch fold lines (event 4009) a diagnostic log holds, in order.
    internal static string[] FoldCensus(string diagnosticLog) =>
    [
        .. File.ReadLines(diagnosticLog)
            .Select(static line => System.Text.Json.JsonElement.Parse(line))
            .Where(static entry => entry.TryGetProperty("Message", out var message) &&
                message.GetString()!.StartsWith("Type switch fold ", StringComparison.Ordinal))
            .Select(static entry => entry.GetProperty("Message").GetString()!),
    ];

    internal static string Source(TypeSwitchFoldCase testCase) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Reflection;
        using System.Runtime.CompilerServices;
        {{testCase.Usings}}

        namespace {{Namespace(testCase)}};

        {{testCase.Declarations}}

        public sealed class PayloadA { }
        public sealed class PayloadB { }
        public sealed class PayloadC { }

        public static class EntryPoint
        {
            private static object? s_kept;
            private static Type? s_type = null;
            private static int s_count;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArmA() { {{testCase.ArmA}} }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArmB() { s_kept = new PayloadB(); return 12; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArmC() { s_kept = new PayloadC(); return 13; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Resolve(Type t)
            {
                {{testCase.Resolve}}
            }

            {{testCase.Members}}

            public static int Run(int input)
            {
                s_count = input;
                {{testCase.Run}}
            }

            public static int Trace() => s_count + (s_type is null ? 0 : 1) + (s_kept is null ? 0 : 2);
        }
        """;
}

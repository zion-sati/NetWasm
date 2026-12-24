// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Copies of callees for the enum and bool constants they test: the copies a program reaches are bounded by the values
// each parameter's type defines, though each copy folds its constant into the ones it passes on.
public sealed class KnownConstantCopyCompilationTests
{
    // Walk passes `level + 1` on, which folds in each copy, past Level's last member while n lasts: one copy per member and
    // no more, so Four's copy calls Walk itself with 5. Flip passes `!b`: two copies. Down passes `n - 1` on an int: none.
    // Fixed's every caller passes 7, so the constant-argument reduction runs a second round over the copies.
    internal const string Recursions = """
        public enum Level { Zero, One, Two, Three, Four }

        public static class EntryPoint
        {
            private static int Walk(Level level, int n) =>
                n == 0 ? (int)level : Walk(level + 1, n - 1) * 3 + (level == Level.Two ? 1 : 0);

            private static int Flip(bool b, int n) => n == 0 ? (b ? 1 : 0) : Flip(!b, n - 1) * 2 + (b ? 1 : 0);

            private static int Down(int n) => n <= 0 ? 0 : Down(n - 1) + n;

            private static int Fixed(int k) => k * 2;

            public static int Run(int input) =>
                Walk(Level.Zero, input + 10) + Flip(true, input + 5) * 100 + Down(input) * 1000 + Fixed(7) * 100000;
        }
        """;

    // Without inlining every copy stays a function, as at the size levels; the speed levels inline Flip's copy for false
    // into the one for true, which calls itself.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, false, false)]
    [InlineData(FinalWasmOptimization.O1, true, true)]
    [InlineData(FinalWasmOptimization.O3, false, false)]
    [InlineData(FinalWasmOptimization.Oz, false, true)]
    public async Task ConstantCopiesStopAtTheValuesTheirTypesDefine(
        FinalWasmOptimization optimization, bool copiesOnly, bool everyCopyStays)
    {
        using var assets = TestAssets.Create();
        // A compile that makes copies without end throws TimeoutException here.
        var result = await Task.Run(
                () => Compile(assets, Recursions, optimization, copiesOnly ? CopiesOnly : null), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromMinutes(5), TestContext.Current.CancellationToken);
        string[] bounded =
        [
            "EntryPoint::Flip[0=i4:0]", "EntryPoint::Flip[0=i4:1]",
            "EntryPoint::Walk[0=i4:0]", "EntryPoint::Walk[0=i4:1]", "EntryPoint::Walk[0=i4:2]", "EntryPoint::Walk[0=i4:3]",
            "EntryPoint::Walk[0=i4:4]",
        ];

        Assert.Equal(everyCopyStays ? bounded : ["EntryPoint::Flip[0=i4:1]"], Copies(result).Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Expected(5), CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0, ManagedKnownArgumentSpecialization.Auto)]
    [InlineData(FinalWasmOptimization.Os, ManagedKnownArgumentSpecialization.Disabled)]
    public void WithoutSpecializationThereAreNoConstantCopies(
        FinalWasmOptimization optimization, ManagedKnownArgumentSpecialization specialization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, Recursions, optimization, new(KnownArgumentSpecialization: specialization));

        Assert.Empty(Copies(result));
        Assert.Equal(Expected(5), CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // string.Equals and StartsWith with a StringComparison are [Intrinsic] methods that switch on it, which desktop's JIT
    // expands for a constant: the copy for Ordinal keeps the ordinal path alone, with no test of the comparison left and
    // no CompareInfo call, and the helper's copies keep their cases (the speed levels inline them into Run). The prefix is no literal,
    // whose compare OrdinalLiteralComparisonRewriter unrolls without a copy.
    private const string Comparisons = """
        using System;

        public enum Mode { Add, Subtract, Multiply, Divide, Negate }

        public static class EntryPoint
        {
            private static int Apply(Mode mode, int a, int b)
            {
                switch (mode)
                {
                    case Mode.Add: return a + b;
                    case Mode.Subtract: return a - b;
                    case Mode.Multiply: return a * b;
                    case Mode.Divide: return a / b;
                    default: return -a;
                }
            }

            public static int Run(int input)
            {
                var left = "abc" + input;
                var right = "ABC" + input;
                var total = 0;
                if (string.Equals(left, right, StringComparison.Ordinal)) total += 1;
                if (string.Equals(left, right, StringComparison.OrdinalIgnoreCase)) total += 2;
                if (left.StartsWith(left.Substring(0, 2), StringComparison.Ordinal)) total += 4;
                return total + Apply(Mode.Multiply, input, 3) * 10 + Apply(Mode.Subtract, input, 3) * 1000;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O1, false, false)]
    [InlineData(FinalWasmOptimization.O1, true, true)]
    [InlineData(FinalWasmOptimization.O3, false, false)]
    [InlineData(FinalWasmOptimization.Oz, false, true)]
    public void AStringComparisonsCopyKeepsItsPathAlone(
        FinalWasmOptimization optimization, bool copiesOnly, bool helperCopiesStay)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, Comparisons, optimization, copiesOnly ? CopiesOnly : null);
        var copies = Copies(result);

        var ordinal = copies["::Equals[2=i4:4]"];
        Assert.DoesNotContain(ordinal.Instructions, static instruction =>
            instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 2 } });
        Assert.DoesNotContain(ordinal.Instructions, static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.DeclaringType.FullName: "System.Globalization.CompareInfo" });
        Assert.Contains("::Equals[2=i4:5]", copies.Keys);
        Assert.Contains("::StartsWith[2=i4:4]", copies.Keys);
        Assert.Equal(helperCopiesStay, copies.ContainsKey("EntryPoint::Apply[0=i4:2]") && copies.ContainsKey("EntryPoint::Apply[0=i4:1]"));
        Assert.Equal(2156, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // The constant rewriter runs twice: before the fold, so the fold decides each test of the value on entry, and again
    // after it, for a fixed argument the body writes. Normalize's copy for Divide stores Multiply under such a test; once
    // the fold has made the store unconditional, the second run reads every later load as Multiply. Without the first
    // run the second substitutes the test but folds only once, so the load after the store stays; without the second,
    // nothing reads that load again. Group's copies, an `is A or C or E` pattern, keep no load either way.
    private const string Rewrites = """
        using System;

        public enum Mode { Add, Subtract, Multiply, Divide, Negate }

        public static class EntryPoint
        {
            private static int Group(Mode mode, int x) => mode is Mode.Add or Mode.Multiply or Mode.Negate ? x + 1 : x - 1;

            private static int Normalize(Mode mode, int x)
            {
                if (mode == Mode.Divide) mode = Mode.Multiply;
                return Group(mode, x) * 3 + (mode == Mode.Multiply ? 1 : 0);
            }

            public static int Run(int input) =>
                Group(Mode.Add, input) + Group(Mode.Subtract, input) * 10 + Normalize(Mode.Divide, input) * 100;
        }
        """;

    [Fact]
    public void BothRewritesLeaveTheCopiesNoLoadOfTheirConstant()
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, Rewrites, FinalWasmOptimization.O1, CopiesOnly);
        var copies = Copies(result);

        foreach (var name in new[] { "EntryPoint::Group[0=i4:0]", "EntryPoint::Group[0=i4:1]", "EntryPoint::Normalize[0=i4:3]" })
        {
            Assert.False(copies[name].Instructions.Any(static instruction =>
                instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } }), name);
        }
        Assert.Contains("EntryPoint::Group[0=i4:2]", copies.Keys);
        // Group(Add, 5) + Group(Subtract, 5) * 10 + (Group(Multiply, 5) * 3 + 1) * 100
        Assert.Equal(6 + 4 * 10 + (6 * 3 + 1) * 100, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // A [NoInlining] method has copies too. Each shares the method's definition, so its function keeps the hint that it
    // is never inlined, and its frames read as the method's.
    private const string Opaque = """
        using System.Runtime.CompilerServices;

        public enum Mode { Add, Subtract, Multiply }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Apply(Mode mode, int x) => mode switch { Mode.Add => x + 1, Mode.Subtract => x - 1, _ => x * 2 };

            public static int Run(int input) => Apply(Mode.Add, input) + Apply(Mode.Multiply, input) * 10;
        }
        """;

    [Fact]
    public void ANoInliningMethodHasCopiesThatAreNeverInlined()
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, Opaque, FinalWasmOptimization.O1);
        var copies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.KnownArguments is not null)
            .ToList();

        Assert.Equal(["Apply[0=i4:0]", "Apply[0=i4:2]"],
            copies.Select(static body => body.Method.Definition.Name + body.Method.KnownArguments!.CanonicalText).Order(StringComparer.Ordinal));
        Assert.All(copies, static body => Assert.True(body.Method.Definition.IsNoInlining));
        Assert.Equal(6 + 10 * 10, CompilerTestSupport.ExecuteWithNode(result.ApplicationModule, assets.Directory, 5));
    }

    // Only the copies: no inlining, and none of the whole-program reductions that fold a call of a copy to its answer.
    internal static readonly WasmOptimizationOverrides CopiesOnly = new(
        ManagedMethodInlining: ManagedMethodInlining.Disabled,
        ConstantArgumentPropagation: ManagedConstantArgumentPropagation.Disabled,
        ConstantCallFolding: ManagedConstantCallFolding.Disabled);

    // Recursions' Run, as desktop computes it.
    private static int Expected(int input)
    {
        static int Walk(int level, int n) => n == 0 ? level : unchecked(Walk(level + 1, n - 1) * 3 + (level == 2 ? 1 : 0));
        static int Flip(bool b, int n) => n == 0 ? (b ? 1 : 0) : Flip(!b, n - 1) * 2 + (b ? 1 : 0);
        static int Down(int n) => n <= 0 ? 0 : Down(n - 1) + n;
        return Walk(0, input + 10) + Flip(true, input + 5) * 100 + Down(input) * 1000 + 14 * 100000;
    }

    private static CompilationResult Compile(
        TestAssets assets, string source, FinalWasmOptimization optimization, WasmOptimizationOverrides? overrides = null)
    {
        var assembly = assets.CompileOptimizedSource("Fixture", source);
        return NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization,
            OptimizationOverrides: overrides));
    }

    // Each copy the program reached, by its method's name and its fixed values, with its body.
    private static Dictionary<string, CilMethodBody> Copies(CompilationResult result) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.KnownArguments is not null)
            .ToDictionary(
                static body => $"{body.Method.DeclaringType.FullName}::{body.Method.Definition.Name}" +
                    body.Method.KnownArguments!.CanonicalText,
                static body => body.Body,
                StringComparer.Ordinal);
}

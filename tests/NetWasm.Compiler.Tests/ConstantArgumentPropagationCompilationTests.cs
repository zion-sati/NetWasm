// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class ConstantArgumentPropagationCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void RuntimeIntrinsicPlaceholdersAreNotConstantProofs(bool optimize, WasmTarget target)
    {
        const string source = """
            using System.Runtime.CompilerServices;
            public struct HasReference { public object? Value; }
            public static class EntryPoint
            {
                public static int Inspect(int marker) => marker +
                    (RuntimeHelpers.IsReferenceOrContainsReferences<HasReference>() ? 100 : 0);
                public static int Run(int input) => Inspect(1);
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("IntrinsicConstantBoundary", source) : assets.CompileSource("IntrinsicConstantBoundary", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target));
        Assert.Equal(101, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, target, result.StaticDataEnd));
    }

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void DefaultProviderFormattingDoesNotRetainTheGeneralFormatter(bool optimize, WasmTarget target)
    {
        const string source = """
            using System.Globalization;
            public static class EntryPoint
            {
                public static int Run(int input) => input.ToString(CultureInfo.InvariantCulture) ==
                    (input < 0 ? "-42" : "42") ? 1 : 0;
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("DefaultProviderRetention", source) : assets.CompileSource("DefaultProviderRetention", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target));
        var methods = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values);

        Assert.DoesNotContain(methods, body => body.Method.DeclaringType.FullName == "System.Number" &&
            (body.Method.Definition.Name is "NumberToString" or "NumberToStringFormat" or "ParseFormatSpecifier" ||
             body.Method.Definition.Name.Contains("FormatInt32Slow", StringComparison.Ordinal)));
        Assert.Equal(1, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
        Assert.Equal(1, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, -42, target, result.StaticDataEnd));
    }

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void PrunesKnownArgumentBranchThroughAnOrdinaryUserPredicate(bool optimize, WasmTarget target)
    {
        const string source = """
            public static class EntryPoint
            {
                public static int NeverCalled() => -100;
                public static bool IsDefault(object? value) => value == null;
                public static int Select(int input, int unused, object? format, object? provider)
                {
                    if (IsDefault(format)) return input;
                    return NeverCalled();
                }
                public static int Run(int input) => Select(input, 0, null, null);
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("ConstantArguments", source) : assets.CompileSource("ConstantArguments", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target));

        Assert.DoesNotContain(result.Program.Methods.Values, body => body.Method.Definition.Name == "NeverCalled");
        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
    }

    // A parameter that reaches more constants than the reducer keeps, some of them forwarded from a caller's own
    // parameter, has no known values: Leaf is called with 40 constants and through Forward with 40 more, past the 64
    // kept, so its switch is not pruned and every call answers as desktop does.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AParameterPastTheConstantLimitThroughAForwarderKeepsItsBranches(bool optimize)
    {
        var direct = string.Join(" + ", Enumerable.Range(0, 40).Select(value => $"Leaf({value})"));
        var forwarded = string.Join(" + ", Enumerable.Range(100, 40).Select(value => $"Forward({value})"));
        var source = $$"""
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Leaf(int value) => value switch { 3 => 30, 120 => 1200, _ => value % 7 };
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Forward(int value) => Leaf(value) + 1;
                public static int Run(int input) => input + {{direct}} + {{forwarded}};
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("ConstantArgumentLimit", source) : assets.CompileSource("ConstantArgumentLimit", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O3));

        static int Leaf(int value) => value switch { 3 => 30, 120 => 1200, _ => value % 7 };
        var expected = 1 + Enumerable.Range(0, 40).Sum(Leaf) + Enumerable.Range(100, 40).Sum(value => Leaf(value) + 1);
        Assert.Equal(expected, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    // A generic method's instantiation takes its constant arguments as a non-generic method does: string's
    // ToUpperInvariant reaches TextInfo's ChangeCaseCommon<ToUpperConversion> with a null instance, and the culture
    // check it guards must go.
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void PrunesKnownArgumentBranchInAGenericInstantiation(bool optimize, WasmTarget target)
    {
        const string source = """
            using System.Runtime.CompilerServices;
            public sealed class Casing
            {
                public bool Known;
                [MethodImpl(MethodImplOptions.NoInlining)]
                public void Populate() => Known = EntryPoint.NeverCalled() > 0;
            }
            public struct Upper { }
            public static class EntryPoint
            {
                public static int NeverCalled() => -100;
                private static int Change<TConversion>(Casing? instance, int input) where TConversion : struct
                {
                    if (instance == null) return input;
                    if (!instance.Known) instance.Populate();
                    return input + 1;
                }
                public static int Run(int input) => Change<Upper>(null, input);
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("GenericConstantArguments", source) : assets.CompileSource("GenericConstantArguments", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target));
        var methods = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values).ToArray();

        Assert.DoesNotContain(methods, body => body.Method.Definition.Name is "Populate" or "NeverCalled");
        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
    }

    // TextInfo.ChangeCaseCommon's shape: the specialized null reaches an inlined callee as its first argument, pushed
    // before the bounds check of the span after it, and the callee's guard on it still folds, so string's
    // ToUpperInvariant keeps nothing of the culture lookup that guard protects.
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void PrunesAnInlinedCalleesGuardOnAnArgumentPushedBeforeABoundsCheck(bool optimize, WasmTarget target)
    {
        const string source = """
            using System;
            using System.Runtime.CompilerServices;
            public sealed class Casing
            {
                public bool Known;
                [MethodImpl(MethodImplOptions.NoInlining)]
                public void Populate() => Known = EntryPoint.NeverCalled() > 0;
            }
            public static class EntryPoint
            {
                public static int NeverCalled() => -100;
                private static readonly Casing s_fallback = new();
                // Writes its parameter, as ChangeCaseCommon's span overload does (instance ??= Invariant), so the
                // inliner keeps the argument in a local, stored after the span's bounds check.
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static int Inner(Casing? instance, ReadOnlySpan<int> values)
                {
                    if (instance == null || instance.Known) return values[0];
                    instance ??= s_fallback;
                    instance.Populate();
                    return -1;
                }
                // Not inlined into Run: the reducer specializes it for its null argument, as it does ChangeCaseCommon.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Outer(Casing? instance, int[] values, int start) => Inner(instance, new ReadOnlySpan<int>(values).Slice(start));
                public static int Run(int input) => Outer(null, [input, input + 1], input & 1);
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("InlinedGuardConstants", source) : assets.CompileSource("InlinedGuardConstants", source);
        // O3, where the managed inliner takes Inner into Outer as it takes the span overload into ChangeCaseCommon.
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: FinalWasmOptimization.O3));
        var methods = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values).ToArray();

        Assert.DoesNotContain(methods, body => body.Method.Definition.Name is "Populate" or "NeverCalled");
        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
        Assert.Equal(44, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 43, target, result.StaticDataEnd));
    }

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void PreservesUnknownCallersAliasingInitializationAndNoInlining(bool optimize, WasmTarget target)
    {
        const string source = """
            using System;
            using System.Runtime.CompilerServices;
            public static class State { public static int Calls; }
            public static class Initialized
            {
                static Initialized() { State.Calls++; }
                public static bool Predicate(object? value) => value == null;
            }
            public static class EntryPoint
            {
                public static int Escape(int value) => value + 1;
                public static int Select(object? value) => value == null ? 3 : 5;
                public static void Mutate(ref int value) { value = 9; }
                public static int AddressTaken(int value) { Mutate(ref value); return value; }
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static bool KeepCall(object? value) => value == null;
                public static int Run(int input)
                {
                    Func<int, int> callback = Escape;
                    var result = Escape(7) + callback(input) + Select(null) + Select("x") + AddressTaken(7);
                    if (!Initialized.Predicate(null) || State.Calls != 1) return -1;
                    if (!KeepCall(null)) return -2;
                    return result;
                }
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("ConstantArgumentBoundaries", source) : assets.CompileSource("ConstantArgumentBoundaries", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target));

        // KeepCall stays a call: the method itself or, where a copy takes its null, the copy, which keeps NoInlining.
        Assert.Contains(result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values),
            body => body.Method.Definition.Name == "KeepCall");
        Assert.Equal(68, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
        Assert.Equal(29, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, target, result.StaticDataEnd));
    }

    // A reference parameter every caller passes one that is not null (a new object or array, a literal, a local the
    // block stored one in, or such a parameter passed on) loses its tests against null: `?? fallback` keeps no
    // fallback, `?? throw` no throw, and `== null` and `!= null` become constants. One caller passing null keeps them.
    [Theory]
    [InlineData(false, false, WasmTarget.Wasm32)]
    [InlineData(false, false, WasmTarget.Wasm64)]
    [InlineData(true, false, WasmTarget.Wasm32)]
    [InlineData(false, true, WasmTarget.Wasm32)]
    [InlineData(true, true, WasmTarget.Wasm64)]
    public void TestsAgainstNullOfParametersNoCallerPassesNullAreDecided(bool optimize, bool passNull, WasmTarget target)
    {
        var source = """
            #nullable enable
            using System;
            using System.Runtime.CompilerServices;
            public sealed class Box { }
            public sealed class Holder
            {
                private readonly Box _box;
                private readonly object _items;
                public string? First;
                public string? Second;
                [MethodImpl(MethodImplOptions.NoInlining)]
                public Holder(Box box, object items, string? text)
                {
                    _box = box ?? throw new ArgumentNullException();
                    _items = items ?? throw new InvalidProgramException();
                    First = Second = text;
                }
                public int Count => _items is object[] items ? items.Length + 1 : 0;
            }
            public static class Messages
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static string Describe(string? text) => text ?? "fallback-text";
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static bool IsNull(string? text) => text == null;
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static bool IsSet(object? value) => value != null;
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int WhenSet(string? text) { if (text != null) return 10; return 20; }
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int WhenNull(string? text) { if (text == null) return 100; return 200; }
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static bool EqualsNull(object? value) => object.Equals(value, null);
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static string Pick(bool flag, string? text, string? other) => Use(flag ? text : other);
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Guarded(bool flag, string? text) { if (flag) Touch(text); return 3; }
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static string? Pass(string? text) => text;
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static string Use(string? text) => text ?? "";
                public static string? Sink;
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Touch(string? text) { Sink = text; }
            }
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var box = new Box();
                    var label = "label";
                    var holder = new Holder(box, new object[input & 1], label);
                    var described = Messages.Describe("given");
            #if PASS_NULL
                    if (input > 100)
                    {
                        new Holder(null!, null!, null);
                        Messages.Describe(null);
                        Messages.IsNull(null);
                        Messages.IsSet(null);
                        Messages.WhenSet(null);
                        Messages.WhenNull(null);
                    }
            #endif
                    var flags = (Messages.IsNull("x") ? 1 : 0) + (Messages.IsSet(new object()) ? 2 : 0) +
                        Messages.WhenSet("x") + Messages.WhenNull("y") + (Messages.EqualsNull(box) ? 1000 : 0);
                    var picked = Messages.Pick((input & 2) != 0, "pick", "other");
                    return holder.Count + described.Length + flags + picked.Length * 10000 + Messages.Guarded(input > 5, "g") +
                        holder.First!.Length * 100000 + Messages.Pass("p")!.Length * 1000000;
                }
            }
            """;
        if (passNull) source = "#define PASS_NULL\n" + source;
        using var assets = TestAssets.Create();
        var assembly = optimize ? assets.CompileOptimizedSource("NonNullArguments", source) : assets.CompileSource("NonNullArguments", source);
        // Copies off: they would give the callers passing null copies of their own, and this test is about what
        // constant argument propagation decides for the methods every caller shares.
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target)
        {
            OptimizationOverrides = new(KnownArgumentSpecialization: ManagedKnownArgumentSpecialization.Disabled),
        });
        var methods = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values).ToArray();
        CilInstruction[] Body(string type, string name) =>
            [.. methods.Single(body => body.Method.DeclaringType.FullName == type && body.Method.Definition.Name == name).Body.Instructions];

        Assert.Equal(passNull, Body("Holder", ".ctor").Any(instruction => instruction.Operation == CilOperation.Throw));
        Assert.Equal(passNull, result.ApplicationModule.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes("fallback-text")) >= 0);
        // Release C# tests a parameter with a branch on it; debug C# compares it into a local first.
        foreach (var (name, operation) in new[]
        {
            ("IsNull", CilOperation.CompareEqual), ("IsSet", CilOperation.CompareGreaterThanUnsigned),
            ("WhenSet", optimize ? CilOperation.BranchIfFalse : CilOperation.CompareGreaterThanUnsigned),
            ("WhenNull", optimize ? CilOperation.BranchIfTrue : CilOperation.CompareEqual),
        })
        {
            Assert.Equal(passNull, Body("Messages", name).Any(instruction => instruction.Operation == operation));
        }
        // Odd inputs allocate one item; inputs with bit 1 set pick "pick" (4), others "other" (5); 7 and 9 call Touch.
        const int fixedPart = 5 + 10 + 200 + 2 + 3 + 500000 + 1000000;
        Assert.Equal(fixedPart + 1 + 50000, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, target, result.StaticDataEnd));
        Assert.Equal(fixedPart + 2 + 40000, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 7, target, result.StaticDataEnd));
        Assert.Equal(fixedPart + 2 + 50000, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 9, target, result.StaticDataEnd));
    }
}

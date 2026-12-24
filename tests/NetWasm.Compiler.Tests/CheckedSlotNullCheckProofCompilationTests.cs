// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// The proof reaches the emitted bodies: from O1 on, the field read, string length and character, array length and
// delegate call a null test covers are proven non-null, and the same accesses with no test before them are not; O0
// proves nothing. Each program runs, so the emitters' forms without the check run too.
public sealed class CheckedSlotNullCheckProofCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ANullTestProvesTheAccessesItCovers(FinalWasmOptimization optimization)
    {
        const string source = """
            using System;
            using System.Runtime.CompilerServices;

            public sealed class Node
            {
                public int Value;
            }

            public static class EntryPoint
            {
                private static Node? s_node;
                private static string? s_text;
                private static int[]? s_array;
                private static Func<int>? s_function;
                private static Node? s_noNode;
                private static string? s_noText;
                private static int[]? s_noArray;
                private static Func<int>? s_noFunction;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Tested(Node? n, string? s, int[]? a, Func<int>? f) =>
                    n != null && s != null && a != null && f != null ? n.Value + s.Length + s[0] + a.Length + f() : -1;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Untested(Node n, string s, string t, int[] a, Func<int> f) => n.Value + s.Length + t[0] + a.Length + f();

                public static int Run(int input)
                {
                    s_node = new Node { Value = input };
                    s_text = "ab";
                    s_array = [5];
                    s_function = () => 7;
                    var tested = Tested(s_node, s_text, s_array, s_function) + Tested(s_noNode, s_noText, s_noArray, s_noFunction);
                    s_node = new Node { Value = 1 };
                    s_text = "abc";
                    s_noText = "xyz";
                    s_array = [1, 2];
                    s_function = () => 3;
                    // Untested's arguments may be null as far as the compiler can tell, so no caller proves them non-null.
                    var known = input > 0;
                    return tested + Untested(known ? s_node : null!, known ? s_text : null!, known ? s_noText : null!,
                        known ? s_array : null!, known ? s_function : null!);
                }
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("CheckedSlotNullCheckProof", source);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization));

        Assert.Equal(optimization == FinalWasmOptimization.O0 ? 0 : 5, ProvenAccesses(compilation, "Tested"));
        Assert.Equal(0, ProvenAccesses(compilation, "Untested"));
        // Tested(1, "ab", [5], 7) + Tested(nulls) + Untested(1, "abc", 'x', [1, 2], 3) = 108 - 1 + 129.
        Assert.Equal(236, ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            compilation.StaticDataEnd));
    }

    // A known-argument copy for a delegate its caller makes (Roslyn's cached static lambda, a closure) reads the
    // delegate's target without a null check from O1 on: every call that reaches the copy passes that delegate. O0
    // makes no copies. Once the lambda is inlined, the cached lambda's copy has no read left: that lambda reads
    // nothing from its instance, so the read is dead and goes, unless inlining or dead values are switched off.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.O1, ManagedMethodInlining.Disabled, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.Oz, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.O3, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Auto)]
    [InlineData(FinalWasmOptimization.O3, ManagedMethodInlining.Auto, ManagedDeadValueElimination.Disabled)]
    public void AKnownDelegateArgumentNeedsNoNullCheck(
        FinalWasmOptimization optimization, ManagedMethodInlining inlining, ManagedDeadValueElimination deadValues)
    {
        const string source = """
            using System;
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Apply(Func<int, int> f, int x) => f(x);

                public static int Run(int input) => Apply(static x => x + 1, input) + Apply(x => x * input, 3);
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("KnownDelegateNullCheckProof", source);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization,
            OptimizationOverrides: new(ManagedMethodInlining: inlining, DeadValueElimination: deadValues)));

        var copies = compilation.Program.Methods.Values.Concat(compilation.Program.ConstructedMethods.Values)
            .Where(static method => method.Method.Definition.Name == "Apply" && method.Method.KnownArguments is not null)
            .ToArray();
        if (optimization == FinalWasmOptimization.O0)
        {
            Assert.Empty(copies);
        }
        else
        {
            Assert.Equal(2, copies.Length);
            Assert.All(copies, copy =>
            {
                var closure = copy.Method.KnownArguments!.Arguments is [{ Value: KnownDelegateObject bound }] &&
                    bound.Method.DeclaringType.FullName?.Contains("DisplayClass", StringComparison.Ordinal) == true;
                var keepsRead = closure || inlining == ManagedMethodInlining.Disabled || deadValues == ManagedDeadValueElimination.Disabled;
                Assert.Equal(keepsRead ? 1 : 0, copy.Body.Instructions.Count(instruction =>
                    instruction.Operation == CilOperation.LoadField && copy.Body.ArrayBoundsProof?.ProvesNonNull(instruction.Offset) == true));
            });
        }
        // (4 + 1) + 3 * 4.
        Assert.Equal(17, ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, 4, WasmTarget.Wasm32,
            compilation.StaticDataEnd));
    }

    // The method's field reads, array lengths and calls whose object its proof shows non-null.
    private static int ProvenAccesses(CompilationResult compilation, string name)
    {
        var body = Assert.Single(compilation.Program.Methods.Values, method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == name).Body;
        return body.Instructions.Count(instruction =>
            instruction.Operation is CilOperation.LoadField or CilOperation.LoadArrayLength or CilOperation.Call or
                CilOperation.CallVirtual &&
            body.ArrayBoundsProof?.ProvesNonNull(instruction.Offset) == true);
    }
}

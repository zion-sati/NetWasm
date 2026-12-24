// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Dead values drops a field read nothing reads once the body's own null check proof finds its reference non-null, here
// after a null test, whether or not the elimination of constructed objects' null checks is on: the proof is about the
// reference, not about removing checks. A read no proof covers keeps its ldfld, which throws on null, and with dead
// values off the proven read stays too.
public sealed class DeadFieldReadCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public sealed class Box
        {
            public int A;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var box = input > 5 ? new Box { A = input } : null;
                return Tested(box) + Unchecked(box);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tested(Box? box)
            {
                if (box != null) _ = box.A;
                return 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Unchecked(Box? box)
            {
                _ = box!.A;
                return 4;
            }
        }
        """;

    [Theory]
    [InlineData(ManagedNewObjectNullCheckElimination.Enabled, ManagedDeadValueElimination.Enabled, 0)]
    [InlineData(ManagedNewObjectNullCheckElimination.Disabled, ManagedDeadValueElimination.Enabled, 0)]
    [InlineData(ManagedNewObjectNullCheckElimination.Enabled, ManagedDeadValueElimination.Disabled, 1)]
    public void ProvenDeadReadGoesWithDeadValues(
        ManagedNewObjectNullCheckElimination nullChecks, ManagedDeadValueElimination deadValues, int reads)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DeadFieldReads", Source);

        var program = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3,
            OptimizationOverrides: new(NewObjectNullCheckElimination: nullChecks, DeadValueElimination: deadValues))).Program;

        Assert.Equal(reads, Reads(Method(program, "Tested")));
        Assert.Equal(1, Reads(Method(program, "Unchecked")));
    }

    private static CilMethodBody Method(ReachableProgram program, string name) =>
        program.Methods.Values.Concat(program.ConstructedMethods.Values).Single(method =>
            method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == name &&
            method.Method.DeclaringType.CanonicalName.EndsWith("EntryPoint", StringComparison.Ordinal)).Body;

    private static int Reads(CilMethodBody body) => body.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadField);
}

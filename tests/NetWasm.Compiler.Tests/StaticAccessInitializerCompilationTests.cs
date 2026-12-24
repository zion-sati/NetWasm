// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A static access runs its type's initializer only where the emitted code checks one, so above O0 the optimizer moves
// a loop test's reads ahead of the loop, and reuses a field read, across an access of a type with no initializer
// (Sink) or a preinitialized one (Limits, Counted), and keeps them in place across an access whose initializer may run
// (a precise constructor, Running and Later, any generic type's, and Counted's when preinitialization is disabled):
// that constructor changes the box the reads see, and each loop runs as many times as on .NET. O0 moves nothing, with
// the same results.
public sealed class StaticAccessInitializerCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class Box
        {
            public int Value;
        }

        // Allocates, so its initializer runs: the box the other initializers change.
        public static class Shared
        {
            public static readonly Box Current = new Box();
        }

        // Its constructor only stores a constant in its own static: preinitialized, nothing runs at an access.
        public static class Limits
        {
            public static int Count = 40;
        }

        // Its field initializer only stores a constant in its own static: preinitialized above O0, nothing runs at an access.
        public static class Counted
        {
            public static int Hits = 5;
        }

        // No initializer: nothing runs at an access.
        public static class Sink
        {
            public static int Hits;
        }

        // Precise: the first access of Hits runs the constructor, which changes the box the loop's test reads.
        public static class Running
        {
            public static int Hits;

            static Running() => Shared.Current.Value += 10;
        }

        // Precise, for the reads without a loop.
        public static class Later
        {
            public static int Hits;

            static Later() => Shared.Current.Value += 7;
        }

        // Each instantiation runs its constructor at its first access, whatever it stores.
        public static class Generic<T>
        {
            public static int Hits;

            static Generic() => Shared.Current.Value += 100;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int QuietLoop(Box box, int input)
            {
                var sum = 0;
                for (var i = 0; i < Limits.Count + box.Value; i++)
                {
                    Sink.Hits++;
                    sum += i;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PreinitializedLoop(Box box, int count)
            {
                var sum = 0;
                for (var i = 0; i < box.Value + count; i++)
                {
                    Counted.Hits++;
                    sum += i;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RunningLoop(Box box, int count)
            {
                var sum = 0;
                for (var i = 0; i < box.Value + count; i++)
                {
                    Running.Hits++;
                    sum += i;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int GenericLoop(Box box, int count)
            {
                var sum = 0;
                for (var i = 0; i < box.Value + count; i++)
                {
                    Generic<int>.Hits++;
                    sum += i;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int QuietTwice(Box box)
            {
                var first = box.Value;
                Sink.Hits++;
                return first * 3 + box.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RunningTwice(Box box)
            {
                var first = box.Value;
                Later.Hits++;
                return first * 3 + box.Value;
            }

            public static int Run(int input)
            {
                var box = Shared.Current;
                box.Value = input;
                var quiet = QuietLoop(box, input) + QuietTwice(box);
                var preinitialized = PreinitializedLoop(box, input + 3);
                var running = RunningLoop(box, input + 1);
                var later = RunningTwice(box);
                var generic = GenericLoop(box, input + 2);
                return quiet + preinitialized * 11 + running * 3 + later * 5 + generic * 7 + Sink.Hits + Counted.Hits + Running.Hits +
                    Later.Hits + Generic<int>.Hits;
            }
        }
        """;

    // As .NET 10 computes them, each input in a process of its own.
    public static TheoryData<int, int> Cases => new()
    {
        { 0, 50540 },
        { 1, 52430 },
        { 2, 54405 },
        { 5, 60840 },
        { 13, 81740 },
        { 40, 192440 },
    };

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0, ManagedStaticPreinitialization.Auto)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1, ManagedStaticPreinitialization.Auto)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedStaticPreinitialization.Auto)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3, ManagedStaticPreinitialization.Auto)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz, ManagedStaticPreinitialization.Auto)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz, ManagedStaticPreinitialization.Auto)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedStaticPreinitialization.Disabled)]
    public void ReadsMoveOnlyAcrossAccessesThatRunNoInitializer(
        WasmTarget target, FinalWasmOptimization optimization, ManagedStaticPreinitialization preinitialization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"StaticAccessInitializer_{target}_{optimization}_{preinitialization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization,
            OptimizationOverrides: new(StaticPreinitialization: preinitialization)));

        foreach (var (input, expected) in Cases.Select(row => row.Data))
        {
            Assert.Equal(expected, ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
        var optimized = optimization != FinalWasmOptimization.O0;
        Assert.Equal(optimized, ReadsOnlyBeforeTheLoop(result, "QuietLoop"));
        Assert.Equal(optimized && preinitialization != ManagedStaticPreinitialization.Disabled,
            ReadsOnlyBeforeTheLoop(result, "PreinitializedLoop"));
        Assert.False(ReadsOnlyBeforeTheLoop(result, "RunningLoop"));
        Assert.False(ReadsOnlyBeforeTheLoop(result, "GenericLoop"));
        Assert.Equal(optimized ? 1 : 2, BoxReads(result, "QuietTwice"));
        Assert.Equal(2, BoxReads(result, "RunningTwice"));
    }

    // Whether every read of Box.Value comes before the method's first unconditional branch, its loop's entry jump: a
    // read the loop's test moved ahead of the loop.
    private static bool ReadsOnlyBeforeTheLoop(CompilationResult result, string method)
    {
        var instructions = Body(result, method).Instructions;
        var entry = instructions.IndexOf(instructions.First(static instruction => instruction.Operation == CilOperation.Branch));
        var reads = instructions.Select(static (instruction, index) => (instruction, index))
            .Where(static read => IsBoxRead(read.instruction)).Select(static read => read.index).ToArray();
        Assert.NotEmpty(reads);
        return reads.All(index => index < entry);
    }

    private static int BoxReads(CompilationResult result, string method) => Body(result, method).Instructions.Count(IsBoxRead);

    private static bool IsBoxRead(CilInstruction instruction) =>
        instruction.Operation == CilOperation.LoadField &&
        instruction.Operand is CilOperand.Entity { Key.MetadataToken: BoxValueToken };

    // Box.Value is the source's first field definition.
    private const int BoxValueToken = 0x04000001;

    private static CilMethodBody Body(CompilationResult result, string method) =>
        result.Program.Methods.Values.Single(body => body.Method.Definition.LoopTwinOf is null &&
            body.Method.Definition.Name == method).Body;
}

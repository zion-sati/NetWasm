// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Counted loops over arrays read their elements through a reference the loop moves: loops counting up and down, by
// two over doubles, reads at i - 1 and i + 1 with a store to another array, an element's address, foreach over arrays
// held in a field and a local, and null arrays, which throw where desktop's loops do, match desktop on every profile
// and target at O3 and Oz. Before a loop its reference sits one step outside the array: past the end of a loop counting
// down (so inside no object for an empty array) and 40 bytes before the elements for a step of five longs, more than
// the array's header on wasm32 and wasm64; those two loops' methods then collect, with the array dead and other arrays
// live, so a GC stress run collects while that reference is still in the frame. A loop entered at a condition that
// does not read the array's length, whose reads a length test in its body bounds, keeps its indexes: nothing proves
// the array non-null before the loop, and a null array with no trips is not read, as on desktop. A loop whose
// `continue` skips the counter's update keeps its indexes, since its reference would move without the counter.
public sealed class ArrayAddressInductionCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ArrayAddressInduction;

        public static class EntryPoint
        {
            private static int[]? s_values;
            private static int[]? s_breakValues;

            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 21; size++)
                {
                    hash = Mix(hash, input switch
                    {
                        0 => SumUp(Ints(size, 3)),
                        1 => (int)SumDown(Longs(size, 5)),
                        2 => (int)StepByTwo(Doubles(size, 7)),
                        3 => Neighbors(Ints(size, 9), new int[size]),
                        4 => AddOne(Ints(size, 11)),
                        5 => ForeachField(Ints(size, 13)),
                        6 => ForeachLocal(size % 3 == 0 ? null : Ints(size, 15)),
                        7 => SumDownShorts(size % 4 == 0 ? null : Shorts(size, 17)),
                        8 => SumUpThenAllocate(Ints(size, 19)),
                        9 => (int)DescendingThenCollect(Longs(size, 23)),
                        10 => (int)LargeStepThenCollect(Longs(size, 29)),
                        11 => Gated(size % 4 == 0 ? null : Ints(size, 31), size % 3),
                        12 => SkipsTheUpdate(Ints(size, 37)),
                        _ => BreakAtLength(size % 4 == 0 ? null : Ints(size, 41), size % 3 + (size & 4), size % 8),
                    });
                    hash = Mix(hash, Churn(size));
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumUp(int[] values)
            {
                var count = values.Length;
                var sum = 0;
                for (var index = 0; index < count; index++) sum += values[index] * (index + 1);
                return sum;
            }

            // The reference starts one element past the end.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long SumDown(long[] values)
            {
                long sum = 0;
                for (var index = values.Length - 1; index >= 0; index--) sum = sum * 3 + values[index];
                return sum;
            }

            // The reference starts two doubles, 16 bytes, before the first element.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double StepByTwo(double[] values)
            {
                var count = values.Length - 1;
                var sum = 0.0;
                for (var index = 0; index < count; index += 2) sum += values[index] * 2 - values[index + 1];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Neighbors(int[] values, int[] results)
            {
                if (results.Length != values.Length) return -1;
                var count = values.Length - 1;
                for (var index = 1; index < count; index++) results[index] = values[index - 1] - values[index + 1];
                var sum = 0;
                foreach (var result in results) sum = sum * 7 + result;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AddOne(int[] values)
            {
                var count = values.Length;
                for (var index = 0; index < count; index++)
                {
                    ref var value = ref values[index];
                    value += index;
                }
                return values.Length == 0 ? 0 : values[0] + values[^1];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ForeachField(int[] values)
            {
                s_values = values;
                var sum = 0;
                foreach (var value in s_values) sum = sum * 5 + value;
                return sum;
            }

            // A null array throws at the loop's condition, as desktop's does.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ForeachLocal(int[]? values)
            {
                try
                {
                    var sum = 0;
                    foreach (var value in values!) sum = sum * 5 + value;
                    return sum;
                }
                catch (NullReferenceException)
                {
                    return -7;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumDownShorts(short[]? values)
            {
                try
                {
                    return SumDownShortsCore(values!);
                }
                catch (NullReferenceException)
                {
                    return -11;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumDownShortsCore(short[] values)
            {
                var sum = 0;
                for (var index = values.Length - 1; index >= 0; index--) sum = sum * 3 + values[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumUpThenAllocate(int[] values)
            {
                var sum = 0;
                var count = values.Length;
                for (var index = 0; index < count; index++) sum += values[index];
                return sum + Churn(count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long DescendingThenCollect(long[] values)
            {
                var kept = Longs(9, 3);
                var seed = values.Length;
                long sum = 0;
                for (var index = values.Length - 1; index >= 0; index--) sum = sum * 3 + values[index];
                sum += Churn(seed);
                foreach (var value in kept) sum = sum * 5 + value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long LargeStepThenCollect(long[] values)
            {
                var kept = Longs(9, 5);
                var count = values.Length;
                long sum = 0;
                for (var index = 0; index < count; index += 5) sum = sum * 7 + values[index];
                sum += Churn(count);
                foreach (var value in kept) sum = sum * 5 + value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Gated(int[]? values, int count)
            {
                try
                {
                    return GatedCore(values!, count);
                }
                catch (NullReferenceException)
                {
                    return -13;
                }
            }

            // With count 0 the loop runs no trips and never reads values.Length, so a null array does not throw.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int GatedCore(int[] values, int count)
            {
                var sum = 0;
                for (var index = 0; index < count && index < values.Length; index++) sum = sum * 3 + values[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BreakAtLength(int[]? values, int count, int stop)
            {
                s_breakValues = values;
                try
                {
                    return BreakAtLengthCore(count, stop);
                }
                catch (NullReferenceException)
                {
                    return -17;
                }
            }

            // The test in the body bounds the read. A loop that stops at its first trip, or runs none, never reads a
            // null array, so it does not throw. The array comes from a field, so no copy of the method knows whether it
            // is null.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BreakAtLengthCore(int count, int stop)
            {
                var values = s_breakValues!;
                var sum = 0;
                for (var index = 0; index < count; index++)
                {
                    if (index == stop) break;
                    if ((uint)index >= (uint)values.Length) break;
                    sum = sum * 3 + values[index];
                }
                return sum;
            }

            // An even element is read three times: `continue` goes back to the condition without the update.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SkipsTheUpdate(int[] values)
            {
                var sum = 0;
                var repeats = 0;
                var index = 0;
                while (index < values.Length)
                {
                    sum = sum * 3 + values[index];
                    if (repeats < 2 && (values[index] & 1) == 0)
                    {
                        repeats++;
                        continue;
                    }
                    repeats = 0;
                    index++;
                }
                return sum;
            }

            // Garbage enough for collections between the loops.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Churn(int seed)
            {
                var total = 0;
                for (var round = 0; round < 64; round++)
                {
                    var garbage = new object[32 + seed];
                    garbage[round % garbage.Length] = new int[16];
                    total += garbage.Length;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Ints(int size, int seed)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * seed * 7919 - 1000;
                return data;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long[] Longs(int size, int seed)
            {
                var data = new long[size];
                for (var index = 0; index < size; index++) data[index] = index * seed * 104729L - 99991;
                return data;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double[] Doubles(int size, int seed)
            {
                var data = new double[size];
                for (var index = 0; index < size; index++) data[index] = index * seed * 0.25 - 3;
                return data;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static short[] Shorts(int size, int seed)
            {
                var data = new short[size];
                for (var index = 0; index < size; index++) data[index] = (short)(index * seed * 31 - 500);
                return data;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void ArrayLoopsMatchDesktopAcrossCompilerProfilesAndTargetsAtO3() =>
        runner.Run(new(
            "ArrayAddressInductionCorpusO3",
            "NetWasm.Correctness.ArrayAddressInduction",
            Source,
            [.. Enumerable.Range(0, 14)])
        {
            Optimization = FinalWasmOptimization.O3,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    [Fact]
    public void ArrayLoopsMatchDesktopAcrossCompilerProfilesAndTargetsAtOz() =>
        runner.Run(new(
            "ArrayAddressInductionCorpusOz",
            "NetWasm.Correctness.ArrayAddressInduction",
            Source,
            [.. Enumerable.Range(0, 14)])
        {
            Optimization = FinalWasmOptimization.Oz,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void ArrayLoopsReadThroughReferences(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ArrayAddressInduction" + target + optimization, Source);

        var reduced = Compile(assets, assembly, target, optimization, null);
        var indexed = Compile(assets, assembly, target, optimization,
            new WasmOptimizationOverrides(LoopStrengthReduction: ManagedLoopStrengthReduction.Disabled));

        var actual = string.Join(", ", Advanced(reduced));
        Assert.True(string.Join(", ", Expected(optimization)) == actual, "advanced: " + actual);
        Assert.Empty(Advanced(indexed));
        foreach (var input in Enumerable.Range(0, 14))
        {
            Assert.Equal(
                CompilerTestSupport.ExecuteWithStandardWasiNode(indexed.ApplicationModule, assets.Directory, input, target, indexed.StaticDataEnd),
                CompilerTestSupport.ExecuteWithStandardWasiNode(reduced.ApplicationModule, assets.Directory, input, target, reduced.StaticDataEnd));
        }
    }

    // The loops each level rewrites, the helpers' fill loops among them. ForeachLocal, SumDownShorts, Gated and
    // BreakAtLength catch the null array's exception, so they hold a protected region. Element range versioning copies
    // BreakAtLengthCore's loop behind a test that its array is not null and holds the loop's range; only that copy is
    // rewritten, and a null array runs the other. GatedCore compares its index with the array's length right before each
    // read, which proves the read: at O3 its copy for an array that is not null is rewritten, and at Oz neither copy is.
    // SkipsTheUpdate's `continue` skips the update, so it is not rewritten. At O3 the unroller and loop versioning have
    // already reshaped AddOne's, Doubles', ForeachField's, Longs', Shorts' and SumUpThenAllocate's loops.
    private static string[] Expected(FinalWasmOptimization optimization) => optimization == FinalWasmOptimization.O3
        ?
        [
            "BreakAtLengthCore", "DescendingThenCollect", "GatedCore", "Ints", "LargeStepThenCollect", "Neighbors", "StepByTwo", "SumDown",
            "SumDownShortsCore", "SumUp",
        ]
        :
        [
            "AddOne", "BreakAtLengthCore", "DescendingThenCollect", "Doubles", "ForeachField", "Ints", "LargeStepThenCollect", "Longs", "Neighbors", "Shorts",
            "StepByTwo", "SumDown", "SumDownShortsCore", "SumUp", "SumUpThenAllocate",
        ];

    private static string[] Advanced(CompilationResult result) =>
        [.. result.Program.Methods.Values
            .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.ArrayAddressInduction.EntryPoint" &&
                Advances(method.Body.Instructions))
            .Select(static method => method.Method.Definition.Name)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    // `p = ref Unsafe.Add(ref p, c)`.
    private static bool Advances(System.Collections.Immutable.ImmutableArray<CilInstruction> instructions)
    {
        for (var index = 2; index + 1 < instructions.Length; index++)
        {
            if (instructions[index] is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value.Definition.Name: "Add" } } &&
                instructions[index + 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } &&
                instructions[index - 1].Operation == CilOperation.LoadInt32 &&
                instructions[index - 2] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } &&
                loaded == stored)
            {
                return true;
            }
        }
        return false;
    }

    private static CompilationResult Compile(TestAssets assets, string assembly, WasmTarget target, FinalWasmOptimization optimization,
        WasmOptimizationOverrides? overrides) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.ArrayAddressInduction.EntryPoint", "Run", [],
            Target: target, Optimization: optimization, OptimizationOverrides: overrides));
}

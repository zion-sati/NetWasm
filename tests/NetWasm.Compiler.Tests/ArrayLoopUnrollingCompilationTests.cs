// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class ArrayLoopUnrollingCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void PreservesTailOverflowAndFloatingOrder(WasmTarget target, bool enabled)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ArrayLoopUnrolling", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: FinalWasmOptimization.O3,
            // Bulk idioms off: Sum would otherwise fold into one ArrayLoops call. Strength reduction off: a loop left
            // as it is would read its elements through a reference the loop moves.
            OptimizationOverrides: new(
                LoopUnrolling: enabled ? ManagedLoopUnrolling.Enabled : ManagedLoopUnrolling.Disabled,
                ArrayLoopIdioms: ManagedArrayLoopIdioms.Disabled,
                LoopStrengthReduction: ManagedLoopStrengthReduction.Disabled)));
        var floating = compilation.Program.Methods.Values.Single(method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "FloatSum");
        Assert.Equal(enabled ? 5 : 1,
            floating.Body.Instructions.Count(instruction => instruction.Operation == CilOperation.LoadArrayElement));
        Assert.Equal(enabled ? 5 : 1, floating.Body.ArrayBoundsProof!.AccessOffsets.Count);
        // Sum's and PairSum's arrays come from calls, so each loop is also copied behind a test of its array, the copy
        // without the array's null checks; both copies are unrolled.
        var integer = compilation.Program.Methods.Values.Single(method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Sum");
        Assert.Equal(enabled ? 10 : 2, integer.Body.ArrayBoundsProof!.AccessOffsets.Count);
        // The struct sum reads each element's fields through its address.
        var pairs = compilation.Program.Methods.Values.Single(method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "PairSum");
        Assert.Equal(enabled ? 10 : 2, pairs.Body.Instructions.Count(instruction =>
            instruction is { Operation: CilOperation.LoadArrayElementAddress } &&
            pairs.Body.Instructions.SkipWhile(candidate => candidate != instruction).Skip(1).First().Operation == CilOperation.Duplicate));
        Assert.Equal(42, ExecuteWithStandardWasiNode(compilation.ApplicationModule,
            assets.Directory, 0, target, compilation.StaticDataEnd));
    }

    // The bound is tested once ahead of the unrolled copy, whose guard stops a group short of it.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ABoundIsTestedOnceBeforeTheLoop(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("BoundTest", """
            using System.Runtime.CompilerServices;
            public static class EntryPoint
            {
                public static int Run(int unused) => Sevens(int.MinValue) == 0 && Sevens(10) == 63 ? 42 : 1;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Sevens(int count)
                {
                    byte sum = 0;
                    for (var i = 1; i < count; i++) sum += 7;
                    return sum;
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        // Four copies and the original: the written guard is proven with the test ahead of it.
        var sevens = compilation.Program.Methods.Values.Single(static method => method.Method.Definition.Name == "Sevens").Body;
        Assert.Equal(5, sevens.Instructions.Count(static instruction =>
            instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 7 } }));
        Assert.Equal(42, ExecuteWithStandardWasiNode(compilation.ApplicationModule,
            assets.Directory, 0, WasmTarget.Wasm32, compilation.StaticDataEnd));
    }

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        public static class EntryPoint
        {
            public static int Run(int unused)
            {
                for (var count = 0; count < 13; count++)
                    if (Sum(count) != unchecked(count * long.MaxValue - count * (count - 1L) / 2)) return 1;
                if (FloatSum() != 1f || DoubleSum() != 1d) return 2;
                if (PartialWrite() != 17) return 3;
                for (var count = 0; count < 13; count++)
                    if (PairSum(count) != unchecked(count * long.MaxValue + count * (count - 1L))) return 5;
                try { NullSum(); return 4; }
                catch (NullReferenceException) { }
                return 42;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Sum(int count)
            {
                var values = Create(count);
                var sum = 0L;
                for (var i = 0; i < values.Length; i++) sum = unchecked(sum + values[i]);
                return sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long[] Create(int count)
            {
                var values = new long[count];
                for (var i = 0; i < values.Length; i++) values[i] = long.MaxValue - i;
                return values;
            }
            private struct Pair
            {
                public int A;
                public long B;
                public byte C;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair[] Pairs(int count)
            {
                var pairs = new Pair[count];
                for (var i = 0; i < pairs.Length; i++) pairs[i] = new Pair { A = i * 3, B = long.MaxValue - i, C = (byte)i };
                return pairs;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long PairSum(int count)
            {
                var sum = 0L;
                foreach (var pair in Pairs(count)) sum = unchecked(sum + pair.A + pair.B);
                return sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long[] NullArray() => null;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long NullSum()
            {
                var values = NullArray();
                var sum = 0L;
                for (var i = 0; i < values.Length; i++) sum += values[i];
                return sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float FloatSum()
            {
                var values = new float[] { 16777216f, 1f, -16777216f, 1f, 16777216f, 1f, -16777216f, 1f };
                var sum = 0f;
                for (var i = 0; i < values.Length; i++) sum += values[i];
                return sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double DoubleSum()
            {
                var values = new double[] { 9007199254740992d, 1d, -9007199254740992d, 1d,
                    9007199254740992d, 1d, -9007199254740992d, 1d };
                var sum = 0d;
                for (var i = 0; i < values.Length; i++) sum += values[i];
                return sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PartialWrite()
            {
                var output = new int[8];
                try { Copy(output); }
                catch (IndexOutOfRangeException) { return output[0] + output[1] + output[2]; }
                return -1;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Copy(int[] output)
            {
                var values = new int[] { 8, 9 };
                var destination = output;
                for (var i = 0; i < destination.Length; i++) destination[i] = values[i];
            }
        }
        """;
}

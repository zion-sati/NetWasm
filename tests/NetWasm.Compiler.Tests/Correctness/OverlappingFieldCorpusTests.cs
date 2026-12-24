// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// A class that places its own fields can lay one over another: a store to one of them changes the other, so an object
// of it that never leaves the method keeps its storage.
public sealed class OverlappingFieldCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.OverlappingFields;

        [StructLayout(LayoutKind.Explicit)]
        public sealed class Same
        {
            [FieldOffset(0)] public int First;
            [FieldOffset(0)] public int Second;
        }

        [StructLayout(LayoutKind.Explicit)]
        public sealed class Bits
        {
            [FieldOffset(0)] public int Whole;
            [FieldOffset(0)] public float Number;
        }

        [StructLayout(LayoutKind.Explicit)]
        public sealed class Halves
        {
            [FieldOffset(0)] public long Whole;
            [FieldOffset(0)] public int Low;
            [FieldOffset(4)] public int High;
        }

        public static class EntryPoint
        {
            public static int Run(int input) => (input % 4) switch
            {
                0 => StoreThroughOther(input),
                1 => ReadBits(input + 0.5f),
                2 => ReadHalf(0x1122334455667788 + input),
                _ => WriteHalf(0x1122334455667788 + input),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreThroughOther(int value)
            {
                var same = new Same();
                same.First = value;
                same.Second = value + 5;
                return same.First;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadBits(float value)
            {
                var bits = new Bits { Number = value };
                return bits.Whole;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadHalf(long value)
            {
                var halves = new Halves { Whole = value };
                return halves.High ^ halves.Low;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WriteHalf(long value)
            {
                var halves = new Halves { Whole = value };
                halves.High = 7;
                return (int)(halves.Whole >> 32) ^ (int)halves.Whole;
            }

            public static int Trace() => 0;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AStoreToOneFieldChangesTheFieldItOverlaps(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "OverlappingFieldCorpus" + optimization,
            "NetWasm.Correctness.OverlappingFields",
            Source,
            [.. Enumerable.Range(0, 8)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}

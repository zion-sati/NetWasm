// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over a struct local whose fields share bytes, against desktop .NET: a store to one field, on some iterations only,
// changes what the next read of another gives. The fields cover each other whole or in part, in a struct field and in a
// struct of their own.
public sealed class OverlappingFieldLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FieldsOverTheSameBytesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("OverlappingFieldLoops", "NetWasm.Correctness.OverlappingFieldLoops", Source, [.. Enumerable.Range(0, 7)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.OverlappingFieldLoops;

        [StructLayout(LayoutKind.Sequential)]
        public struct Two
        {
            public int First;
            public int Second;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct Bits
        {
            [FieldOffset(0)] public int Whole;
            [FieldOffset(0)] public float Real;
            [FieldOffset(4)] public int High;
            [FieldOffset(0)] public long Wide;
            [FieldOffset(0)] public Two Pair;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Holder
        {
            public int Before;
            public Bits Inner;
        }

        public static class EntryPoint
        {
            private static readonly int[] Data = { 3, 1, 4, 1, 5, 9, 2, 6 };

            public static int Trace() => 0;

            public static int Run(int input) => input switch
            {
                0 => AnIntUnderAFloat(17),
                1 => AFloatOverAnInt(17),
                2 => BothStored(17),
                3 => ALongOverTwoInts(17),
                4 => HalvesOfALong(17),
                5 => AStructOverAScalar(17),
                _ => ANestedUnion(17),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AnIntUnderAFloat(int count)
            {
                Bits bits = default;
                int log = 0;
                float sum = 0;
                for (int index = 0; index < count; index++)
                {
                    log = log * 3 + bits.Whole;
                    if (Data[index & 7] > 2) bits.Whole = 0x3F800000 + (index << 20);
                    if (Data[index & 7] > 3) sum += bits.Real;
                }
                return log * 31 + BitConverter.SingleToInt32Bits(sum) + bits.Whole;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AFloatOverAnInt(int count)
            {
                Bits bits = default;
                int log = 0;
                float sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum += bits.Real;
                    if (Data[index & 7] > 2) bits.Real = index + 1;
                    if (Data[index & 7] > 3) log = log * 3 + bits.Whole;
                }
                return log * 31 + BitConverter.SingleToInt32Bits(sum) + bits.Whole;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BothStored(int count)
            {
                Bits bits = default;
                int log = 0;
                float sum = 0;
                for (int index = 0; index < count; index++)
                {
                    if (Data[index & 7] > 3) bits.Real = index + 1;
                    if ((index & 3) == 1) bits.Whole += 1 << 23;
                    if ((index & 1) == 0) log = log * 3 + bits.Whole;
                    if ((index & 1) == 1) sum += bits.Real;
                }
                return log * 31 + BitConverter.SingleToInt32Bits(sum) + bits.Whole;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ALongOverTwoInts(int count)
            {
                Bits bits = default;
                long log = 0;
                for (int index = 0; index < count; index++)
                {
                    log = log * 3 + bits.Wide;
                    if (Data[index & 7] > 3) bits.High = index;
                    if ((index & 3) == 1) bits.Wide += 5;
                    if ((index & 1) == 0) log += bits.High;
                }
                return (int)(log ^ log >> 32) * 31 + (int)(bits.Wide >> 32) + bits.Whole;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HalvesOfALong(int count)
            {
                Bits bits = default;
                int log = 0;
                for (int index = 0; index < count; index++)
                {
                    log = log * 3 + bits.Whole + bits.High * 7;
                    if (Data[index & 7] > 3) bits.Wide = ((long)index << 33) + index;
                    if ((index & 3) == 1) bits.High--;
                }
                return log * 31 + bits.Whole + bits.High;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AStructOverAScalar(int count)
            {
                Bits bits = default;
                int log = 0;
                for (int index = 0; index < count; index++)
                {
                    log = log * 3 + bits.Whole + bits.Pair.Second;
                    if (Data[index & 7] > 3) bits.Pair.First = index * 5;
                    if ((index & 3) == 1) bits.High = index;
                    if ((index & 3) == 2) bits.Pair.Second++;
                }
                return log * 31 + bits.Whole + bits.High;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ANestedUnion(int count)
            {
                Holder holder = default;
                int log = 0;
                float sum = 0;
                for (int index = 0; index < count; index++)
                {
                    log = log * 3 + holder.Inner.Whole + holder.Before;
                    if (Data[index & 7] > 2) holder.Inner.Whole = 0x3F800000 + (index << 20);
                    if (Data[index & 7] > 3) sum += holder.Inner.Real;
                    if ((index & 3) == 1) holder.Before = index;
                }
                return log * 31 + BitConverter.SingleToInt32Bits(sum) + holder.Inner.Whole + holder.Before;
            }
        }
        """;
}

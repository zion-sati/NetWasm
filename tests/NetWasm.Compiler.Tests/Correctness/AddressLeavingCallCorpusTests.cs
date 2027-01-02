// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class AddressLeavingCallCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsWithACallThatLeavesAnAddressMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("AddressLeavingCalls", "NetWasm.Correctness.AddressLeavingCalls", Source, [.. Enumerable.Range(0, 11)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        #pragma warning disable CS8500
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.AddressLeavingCalls;

        [StructLayout(LayoutKind.Sequential)]
        public struct Row { public int A; public int B; public int C; public int D; }

        public struct Two { public nint First; public nint Second; }

        public ref struct Carrier { public Span<int> View; public int Count; }

        public ref struct Slot { public ref byte To; public Slot(ref byte to) => To = ref to; }

        public static class Leave
        {
            public static Two Number;
            public static int Calls;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Touch() => Calls++;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Unaligned(ref Row row, ref byte slot)
            {
                row.B += 3;
                Unsafe.WriteUnaligned(ref slot, MemoryMarshal.CreateSpan(ref row.A, 4));
            }

            private static void Put<T>(ref T slot, T value) where T : allows ref struct => slot = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Generic(ref Row row, ref Span<int> slot)
            {
                row.B += 3;
                Put(ref slot, MemoryMarshal.CreateSpan(ref row.A, 4));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Cast(ref Row row, ref byte slot)
            {
                row.B += 3;
                Unsafe.As<byte, Span<int>>(ref slot) = MemoryMarshal.CreateSpan(ref row.A, 4);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void ByValue(ref Row row, Slot slot)
            {
                row.B += 3;
                Unsafe.WriteUnaligned(ref slot.To, MemoryMarshal.CreateSpan(ref row.A, 4));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Between(ref Row row, ref Span<int> slot)
            {
                row.B += 3;
                var made = MemoryMarshal.CreateSpan(ref row.A, 4);
                Touch();
                slot = made;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Whole(ref Row row, ref byte slot)
            {
                row.B += 3;
                Carrier carrier = default;
                carrier.View = MemoryMarshal.CreateSpan(ref row.A, 4);
                Unsafe.WriteUnaligned(ref slot, carrier);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static unsafe void Bits(ref Row row)
            {
                row.B += 3;
                Number = Unsafe.BitCast<Span<int>, Two>(MemoryMarshal.CreateSpan(ref row.A, 4));
            }

            public static unsafe Span<int> Found() => Number.First == 0 ? default : new Span<int>((void*)Number.First, 4);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static unsafe void Pointed(ref Row row, nint slot)
            {
                row.B += 3;
                ref Carrier to = ref *(Carrier*)slot;
                to.View = MemoryMarshal.CreateSpan(ref row.A, 4);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Field(ref Row row, ref byte slot)
            {
                row.B += 3;
                Unsafe.As<byte, Carrier>(ref slot).View = MemoryMarshal.CreateSpan(ref row.A, 4);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Numbers(ref Row row)
            {
                row.B += 3;
                Two two = default;
                Unsafe.As<Two, Carrier>(ref two).View = MemoryMarshal.CreateSpan(ref row.A, 4);
                Number = two;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Nothing(ref Row row, ref Span<int> slot)
            {
                row.B += 3;
                slot = default;
            }
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input) => input switch
            {
                0 => WrittenUnaligned(40),
                1 => PutGeneric(40),
                2 => CastSlot(40),
                3 => SlotByValue(40),
                4 => CallBetween(40),
                5 => CarrierWritten(40),
                6 => BitCast(40),
                7 => Done(40),
                8 => PointedSlot(40),
                9 => FieldSlot(40),
                10 => NumberSlot(40),
                _ => 0,
            };

            private static int WrittenUnaligned(int count)
            {
                Row row = default;
                row.B = 3;
                Span<int> view = default;
                ref byte slot = ref Unsafe.As<Span<int>, byte>(ref view);
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = view;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Unaligned(ref row, ref slot);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int PutGeneric(int count)
            {
                Row row = default;
                row.B = 3;
                Span<int> view = default;
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = view;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Generic(ref row, ref view);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int CastSlot(int count)
            {
                Row row = default;
                row.B = 3;
                Span<int> view = default;
                ref byte slot = ref Unsafe.As<Span<int>, byte>(ref view);
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = view;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Cast(ref row, ref slot);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int SlotByValue(int count)
            {
                Row row = default;
                row.B = 3;
                Span<int> view = default;
                var slot = new Slot(ref Unsafe.As<Span<int>, byte>(ref view));
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = view;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.ByValue(ref row, slot);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int CallBetween(int count)
            {
                Row row = default;
                row.B = 3;
                Span<int> view = default;
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = view;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Between(ref row, ref view);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int CarrierWritten(int count)
            {
                Row row = default;
                row.B = 3;
                Carrier carrier = default;
                ref byte slot = ref Unsafe.As<Carrier, byte>(ref carrier);
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = carrier.View;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Whole(ref row, ref slot);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int BitCast(int count)
            {
                Row row = default;
                row.B = 3;
                Leave.Number = default;
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = Leave.Found();
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Bits(ref row);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static unsafe int PointedSlot(int count)
            {
                Row row = default;
                row.B = 3;
                Carrier carrier = default;
                var slot = (nint)(&carrier);
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = carrier.View;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Pointed(ref row, slot);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int FieldSlot(int count)
            {
                Row row = default;
                row.B = 3;
                Carrier carrier = default;
                ref byte slot = ref Unsafe.As<Carrier, byte>(ref carrier);
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = carrier.View;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Field(ref row, ref slot);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int NumberSlot(int count)
            {
                Row row = default;
                row.B = 3;
                Leave.Number = default;
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = Leave.Found();
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Numbers(ref row);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }

            private static int Done(int count)
            {
                Row row = default;
                row.B = 3;
                Span<int> view = default;
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.D = row.D + i;
                        row.A = row.A + 1;
                        var seen = view;
                        if (seen.Length != 0) seen[3] += 100;
                    }
                    else Leave.Nothing(ref row, ref view);
                }
                return ((row.A * 31 + row.B) * 31 + row.C) * 31 + row.D;
            }
        }
        """;
}

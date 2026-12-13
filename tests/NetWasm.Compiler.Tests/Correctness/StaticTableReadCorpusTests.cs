// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Tables in a static's initial data read through Unsafe by a masked index, as the math ports read musl's tables: an
// entry and the one after it by an int index and by a native one made from a ulong, a byte by its offset, and a ref
// local into the table read twice. Each read's address stays inside the data, so it cannot be 0: where the span's
// reference is inlined (Oz and O3) the reads carry no null check, and every level returns desktop's values.
public sealed class StaticTableReadCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void TableReadsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "StaticTableReadCorpus",
            "NetWasm.Correctness.StaticTableRead",
            Source,
            [0, 1, 2, 3, 7, 8, 15, 16, 31, 32, 255, -1, -8, int.MinValue, int.MaxValue, 123456789])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // The ldobj instructions of each reader that the body's proof covers: all of them at Oz and O3, none at O0, where
    // every access through a managed address is checked. O1 inlines nothing, so its addresses come from
    // MemoryMarshal.GetReference's call rather than the static's and this proof has nothing to read.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ReadsInsideTheDataAreNotChecked(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StaticTableReadShape", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.StaticTableRead.EntryPoint", "Run", [],
            Optimization: optimization));
        var inlined = optimization != FinalWasmOptimization.O0;

        foreach (var name in new[] { "Pair", "Masked", "Byte", "Twice" })
        {
            var (reads, proven) = Reads(result, name);
            Assert.True(reads > 0, name);
            Assert.True(inlined ? proven == reads : proven == 0, $"{name}: {proven} of {reads} reads proven");
        }
        // Past the data's end, or by an index nothing bounds, the read keeps its check.
        foreach (var name in new[] { "PastTheEnd", "Unbounded" })
        {
            var (reads, proven) = Reads(result, name);
            Assert.True(reads > 0 && proven == 0, $"{name}: {proven} of {reads} reads proven");
        }
    }

    private static (int Reads, int Proven) Reads(CompilationResult result, string name)
    {
        var bodies = result.Program.Methods.Values
            .Where(method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.StaticTableRead.EntryPoint" &&
                method.Method.Definition.Name == name)
            .Select(static method => method.Body)
            .ToArray();
        var reads = bodies.SelectMany(static body => body.Instructions.Where(static instruction =>
            instruction.Operation == CilOperation.LoadObject).Select(instruction => (body, instruction))).ToArray();
        return (reads.Length, reads.Count(static read =>
            read.body.ArrayBoundsProof?.NonNullOffsets.Contains(read.instruction.Offset) == true));
    }

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.StaticTableRead;

        public static class EntryPoint
        {
            private static ReadOnlySpan<ulong> Table =>
            [
                0x3FF0000000000000, 0x3C9B3B4F1A88BF6E, 0x3FEFF63DA9FB3335, 0xBC7D2F8FE5A5B3C2,
                0x3FEFEC9A3E778061, 0x3C8C2BBB1C6E5D19, 0x3FEFE315E86E7F85, 0xBC81D20A0DA2E7C3,
                0x3FEFD9B0D3158574, 0x3C6E2B0F0D7C2A11, 0x3FEFD06B29DDF6DE, 0xBC5B0F6A3D4E8C21,
                0x3FEFC74518759BC8, 0x3C8A7D9F3E1B2C47, 0x3FEFBE3ECAC6F383, 0xBC7C1E6B4D2A9F05,
            ];

            private static ReadOnlySpan<byte> Bytes =>
            [
                3, 1, 4, 1, 5, 9, 2, 6, 5, 3, 5, 8, 9, 7, 9, 3, 2, 3, 8, 4, 6, 2, 6, 4, 3, 3, 8, 3, 2, 7, 9, 5,
            ];

            // An entry and the next by an int index masked into the table, as musl's exp2 reads its pairs.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ulong Pair(int seed)
            {
                var index = 2 * (seed & 7);
                ref var entry = ref Unsafe.Add(ref MemoryMarshal.GetReference(Table), index);
                return entry ^ (Unsafe.Add(ref entry, 1) << 1);
            }

            // The same by a native index made from a ulong mask, as the ports' (nint)idx.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ulong Masked(ulong bits)
            {
                var index = 2 * (bits & 7);
                ref var entry = ref Unsafe.Add(ref MemoryMarshal.GetReference(Table), (nint)index);
                return entry + Unsafe.Add(ref entry, 1);
            }

            // A byte by its offset into the data.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static byte Byte(int seed) =>
                Unsafe.AddByteOffset(ref MemoryMarshal.GetReference(Bytes), (nint)(seed & 31));

            // A ref local into the table, read twice.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ulong Twice(int seed)
            {
                ref var entry = ref Unsafe.Add(ref MemoryMarshal.GetReference(Table), seed & 15);
                var first = entry;
                return first * 3 + entry;
            }

            // An address that may be the one just past the data: the read, taken only at the last entry, keeps its
            // check.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ulong PastTheEnd(int seed)
            {
                ref var entry = ref Unsafe.Add(ref MemoryMarshal.GetReference(Table), 15 + (seed & 1));
                return (seed & 1) == 0 ? entry : 0;
            }

            private static int s_index;

            // An index read from a static, which nothing bounds.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ulong Unbounded() => Unsafe.Add(ref MemoryMarshal.GetReference(Table), s_index);

            public static int Run(int input)
            {
                s_index = input & 15;
                var hash = Pair(input) ^ Masked((ulong)(uint)input * 0x9E3779B97F4A7C15UL) ^ Byte(input) ^ Twice(input) * 7 ^
                    PastTheEnd(input) ^ Unbounded();
                return (int)(hash ^ hash >> 32);
            }

            public static int RunDesktop(int input) => Run(input);

            public static int Trace() => 0;
        }
        """;
}

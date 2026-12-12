// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// An array or string longer than .NET allows, or one too large for memory, is an OutOfMemoryException the program
// catches and carries on after, as on .NET 11, never a trap. Every request here is refused by its length before memory
// grows, so the result does not depend on how much memory the host grants.
public sealed class AllocationLimitCorpusTests(CorrectnessTestRunner runner)
{
    // .NET 11's checksum.
    private const int Expected = -613648257;

    // The linked runtime's allocators.
    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked")]
    [InlineData("Debug-Wasm64-Direct-Linked")]
    [InlineData("Release-Wasm32-Direct-Linked")]
    [InlineData("Release-Wasm64-Direct-Linked")]
    [InlineData("Debug-Wasm32-Optimized-Linked")]
    [InlineData("Debug-Wasm64-Optimized-Linked")]
    [InlineData("Release-Wasm32-Optimized-Linked")]
    [InlineData("Release-Wasm64-Optimized-Linked")]
    public void LengthsPastTheLimitsAreOutOfMemoryExceptions(string cell) =>
        runner.Run(new("AllocationLimits", "AllocationLimits", Source, [41])
        {
            ExpectedReturnValue = Expected,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    // The compiler tests' JavaScript host, whose allocators stand in for the runtime's.
    [Fact]
    public void TheTestHostRefusesTheSameLengths() =>
        runner.Run(new("AllocationLimitsSimulated", "AllocationLimits", Source, [41])
        {
            ExpectedReturnValue = Expected,
            ExposesLegacyTrace = false,
            ExecuteOptimizedWasm = true,
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.InteropServices;

        namespace AllocationLimits;

        public static class EntryPoint
        {
            private struct Empty
            {
            }

            public static int Run(int input)
            {
                // Zero, from the input, so no length is a constant.
                var k = input - 41;
                var checksum = 17;
                void Add(int value) => checksum = unchecked(checksum * 31 + value);
                void Allocate(Func<long> allocate)
                {
                    try
                    {
                        Add((int)allocate());
                    }
                    catch (OutOfMemoryException)
                    {
                        Add(11);
                    }
                    catch (OverflowException)
                    {
                        Add(7);
                    }
                }

                // A string longer than .NET allows is an OutOfMemoryException, as for arrays. Desktop .NET 10 and 11 on
                // ARM64, LoongArch64 and RISC-V 64 throw OverflowException instead (dotnet/runtime#139185; .NET 9 threw
                // OOM): RhNewString's overflow path in src/coreclr/runtime/{arm64,loongarch64,riscv64}/AllocFast.S asks
                // for it, though the comment above it says OOM, which the amd64, i386 and arm stubs throw. Counting that
                // one as the OOM it stands for keeps the desktop checksum the same on every host. NetWasm reports Wasm
                // here, so it must throw OOM.
                var stringOverflowMeansOutOfMemory = RuntimeInformation.ProcessArchitecture is
                    Architecture.Arm64 or Architecture.LoongArch64 or Architecture.RiscV64;
                void AllocateString(Func<long> allocate)
                {
                    try
                    {
                        Add((int)allocate());
                    }
                    catch (OutOfMemoryException)
                    {
                        Add(11);
                    }
                    catch (OverflowException) when (stringOverflowMeansOutOfMemory)
                    {
                        Add(11);
                    }
                    catch (OverflowException)
                    {
                        Add(7);
                    }
                }

                Add(Array.MaxLength);
                Allocate(() => new byte[0x7FFFFFC8 + k].Length);
                Allocate(() => new byte[int.MaxValue - k].Length);
                Allocate(() => new char[int.MaxValue - k].Length);
                Allocate(() => new int[int.MaxValue - k].Length);
                Allocate(() => new long[int.MaxValue - k].Length);
                Allocate(() => new decimal[int.MaxValue - k].Length);
                Allocate(() => new Empty[int.MaxValue - k].Length);
                Allocate(() => new object[int.MaxValue - k].Length);
                Allocate(() => new string[0x7FFFFFC8 + k].Length);
                Allocate(() => new List<int> { Capacity = int.MaxValue - k }.Capacity);
                Allocate(() => new List<byte> { Capacity = int.MaxValue - k }.Capacity);
                Allocate(() => GC.AllocateUninitializedArray<byte>(int.MaxValue - k).Length);
                Allocate(() => GC.AllocateUninitializedArray<long>(int.MaxValue - k).Length);
                Allocate(() => GC.AllocateArray<byte>(int.MaxValue - k).Length);
                Allocate(() => Array.CreateInstance(typeof(byte), int.MaxValue - k).Length);
                Allocate(() => Array.CreateInstance(typeof(long), int.MaxValue - k).Length);
                AllocateString(() => new string('a', 0x3FFFFFE0 + k).Length);
                AllocateString(() => new string('a', int.MaxValue - k).Length);
                AllocateString(() => string.Create(0x3FFFFFE0 + k, 0, static (_, _) => { }).Length);
                Allocate(() => new int[-1 - k].Length);
                Allocate(() => GC.AllocateUninitializedArray<byte>(-1 - k).Length);

                // A 32-bit process cannot address four gigabytes, so .NET there refuses these too. A 64-bit one
                // allocates them, so the desktop run that gave the checksum skips them.
                if (IntPtr.Size == 4)
                {
                    try
                    {
                        _ = new long[0x20000001 + k];
                        return 1;
                    }
                    catch (OutOfMemoryException)
                    {
                    }

                    try
                    {
                        _ = new int[0x40000000 + k];
                        return 2;
                    }
                    catch (OutOfMemoryException)
                    {
                    }
                }

                // The program carries on after each.
                var values = new int[input];
                for (var index = 0; index < values.Length; index++) values[index] = index;
                foreach (var value in values) Add(value);
                return checksum;
            }
        }
        """;
}

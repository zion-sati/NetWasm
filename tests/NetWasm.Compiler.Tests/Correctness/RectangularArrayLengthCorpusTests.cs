// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// A multidimensional array may hold as many elements as 32 bits count, each dimension up to Array.MaxLength, as on
// CoreCLR. Length converts the count checked, so past int.MaxValue it throws OverflowException while LongLength,
// Clear, Copy and GetValue/SetValue reach every element.
public sealed class RectangularArrayLengthCorpusTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string> LinkedCells() => new()
    {
        "Debug-Wasm32-Direct-Linked",
        "Debug-Wasm64-Direct-Linked",
        "Release-Wasm32-Direct-Linked",
        "Release-Wasm64-Direct-Linked",
        "Debug-Wasm32-Optimized-Linked",
        "Debug-Wasm64-Optimized-Linked",
        "Release-Wasm32-Optimized-Linked",
        "Release-Wasm64-Optimized-Linked",
    };

    public static TheoryData<string> LinkedWasm64Cells() => new()
    {
        "Debug-Wasm64-Direct-Linked",
        "Release-Wasm64-Direct-Linked",
        "Debug-Wasm64-Optimized-Linked",
        "Release-Wasm64-Optimized-Linked",
    };

    // Every request is decided by its shape before memory grows, so the result does not depend on the memory the host
    // grants.
    [Theory]
    [MemberData(nameof(LinkedCells))]
    public void ShapesPastTheLimitsAreOutOfMemoryExceptions(string cell) =>
        runner.Run(new("RectangularArrayLimits", "RectangularArrayLimits", LimitsSource, [41])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    // The compiler tests' JavaScript host, whose allocator stands in for the runtime's.
    [Fact]
    public void TheTestHostRefusesTheSameShapes() =>
        runner.Run(new("RectangularArrayLimitsSimulated", "RectangularArrayLimits", LimitsSource, [41])
        {
            ExposesLegacyTrace = false,
            ExecuteOptimizedWasm = true,
        });

    // Over a gigabyte of bytes, more elements than a dimension may hold but fewer than int.MaxValue.
    [Theory]
    [MemberData(nameof(LinkedCells))]
    public void AnArrayPastAGigabyteAllocatesAndClears(string cell) =>
        runner.Run(new("RectangularArrayGigabyte", "RectangularArrayGigabyte", GigabyteSource, [41])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    // More elements than int.MaxValue: two gigabytes, which only wasm64 can address.
    [Theory]
    [MemberData(nameof(LinkedWasm64Cells))]
    public void AnArrayPastIntMaxValueReachesEveryElement(string cell) =>
        runner.Run(new("RectangularArrayPastIntMax", "RectangularArrayPastIntMax", PastIntMaxSource, [41])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string LimitsSource = """
        using System;

        namespace RectangularArrayLimits;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                // Zero, from the input, so no length is a constant.
                var k = input - 41;
                var checksum = 17;
                void Add(long value) => checksum = unchecked(checksum * 31 + (int)value + (int)(value >> 32));
                void Allocate(Func<long> allocate)
                {
                    try
                    {
                        Add(allocate());
                    }
                    catch (OutOfMemoryException)
                    {
                        Add(11);
                    }
                    catch (OverflowException)
                    {
                        Add(7);
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        Add(5);
                    }
                }

                Allocate(() => new byte[0x7FFFFFC7 + k, 0].LongLength);
                Allocate(() => new byte[0, 0x7FFFFFC7 + k].LongLength);
                Allocate(() => new byte[0x7FFFFFC8 + k, 0].LongLength);
                Allocate(() => new byte[0x7FFFFFFF - k, 0].LongLength);
                Allocate(() => new byte[0, 0x7FFFFFFF - k].LongLength);
                Allocate(() => new int[3, 0x7FFFFFC8 + k, 0].LongLength);
                Allocate(() => new byte[0x10000 + k, 0x10000].LongLength);
                Allocate(() => new byte[0x10000 + k, 0x10000, 0].LongLength);
                Allocate(() => new long[0x10000 + k, 0x10000].LongLength);
                Allocate(() => new byte[0x7FFFFFC7 + k, 3].LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), 0x7FFFFFC8 + k, 0).LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), 0x7FFFFFC7 + k, 0).LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), 0x10000 + k, 0x10000).LongLength);
                Allocate(() => new byte[-1 - k, 2].LongLength);

                // CoreCLR checks the dimensions first to last: an element count past 32 bits is out of memory where
                // it is reached, a negative length is an overflow where it is reached, and a lower bound whose last
                // index passes int.MaxValue is out of range where it is reached; a length past Array.MaxLength is out
                // of memory only after every dimension.
                Allocate(() => new byte[0, 0x10000 + k, 0x10000].LongLength);
                Allocate(() => new byte[0x10000 + k, 0x10000, -1 - k].LongLength);
                Allocate(() => new byte[-1 - k, 0x10000, 0x10000].LongLength);
                Allocate(() => new byte[0x7FFFFFC8 + k, -1 - k].LongLength);
                Allocate(() => new byte[0x7FFFFFC8 + k, 0x10000, 0x10000].LongLength);
                Allocate(() => new byte[0, 0x7FFFFFC8 + k].LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), 0x10000 + k, 0x10000, 0).LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), 0x10000 + k, 0x10000, -1 - k).LongLength);
                Allocate(() => Array.CreateInstance(typeof(string), 0x10000 + k, 0x10000, 0).LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), new[] { 0x10000 + k, 0x10000, 2 }, new[] { 0, 0, int.MaxValue }).LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), new[] { 2 + k, 2 }, new[] { 0, int.MaxValue }).LongLength);
                Allocate(() => Array.CreateInstance(typeof(string), new[] { 2 + k, 2 }, new[] { 0, int.MaxValue }).LongLength);
                Allocate(() => Array.CreateInstance(typeof(byte), new[] { 2 + k, 2 }, new[] { 0, int.MaxValue - 1 }).LongLength);

                // The program carries on after each.
                var small = new int[2 + k, 3];
                small[1, 2] = input;
                foreach (int value in small) Add(value);
                return checksum;
            }
        }
        """;

    private const string GigabyteSource = """
        using System;

        namespace RectangularArrayGigabyte;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var k = input - 41;
                var checksum = 17;
                void Add(long value) => checksum = unchecked(checksum * 31 + (int)value + (int)(value >> 32));

                // 0x40008000 elements: past the 0x3FFFFFFF a single dimension needs no more than.
                var large = new byte[0x8000 + k, 0x8001];
                var total = large.Length;
                Add(total);
                Add(large.LongLength);
                Add(large.GetLength(0));
                Add(large.GetLength(1));
                large[0, 0] = 3;
                large[0x4000, 0x4000] = 9;
                large[0x7FFF, 0x8000] = 5;
                large.SetValue((byte)6, 0x7FFF, 0x7FFF);
                Add(large[0x7FFF, 0x7FFF]);
                Add((byte)large.GetValue(0x7FFF, 0x8000)!);

                // Copy and Clear take flattened indices.
                Array.Copy(large, 0, large, total - 3, 1);
                Add(large[0x7FFF, 0x7FFE]);
                try
                {
                    Array.Copy(large, 0, large, total - 1, 2);
                }
                catch (ArgumentException)
                {
                    Add(13);
                }

                Array.Clear(large, total - 2, 2);
                Add(large[0x7FFF, 0x7FFF] + large[0x7FFF, 0x8000]);
                try
                {
                    Array.Clear(large, total - 2, 3);
                }
                catch (IndexOutOfRangeException)
                {
                    Add(17);
                }

                Add(large[0x4000, 0x4000] + large[0, 0]);
                Array.Clear(large);
                Add(large[0x4000, 0x4000] + large[0, 0] + large[0x7FFF, 0x7FFE]);
                return checksum;
            }
        }
        """;

    private const string PastIntMaxSource = """
        using System;
        using System.Collections;

        namespace RectangularArrayPastIntMax;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var k = input - 41;
                var checksum = 17;
                void Add(long value) => checksum = unchecked(checksum * 31 + (int)value + (int)(value >> 32));

                // 0x80010000 elements, so the last row's flattened indices pass int.MaxValue.
                var large = new byte[0x10000 + k, 0x8001];
                Add(large.LongLength);
                Add(large.GetLongLength(0));
                Add(large.GetLength(1));
                try
                {
                    Add(large.Length);
                }
                catch (OverflowException)
                {
                    Add(7);
                }

                try
                {
                    Add(((ICollection)large).Count);
                }
                catch (OverflowException)
                {
                    Add(7);
                }

                large[0xFFFF, 0x8000] = 5;
                large[0x7FFF, 0x8000] = 4;
                large.SetValue((byte)8, 0xFFFF, 0x7FFF);
                Add(large[0xFFFF, 0x7FFF]);
                Add((byte)large.GetValue(0xFFFF, 0x8000)!);
                Add((byte)large.GetValue(0x7FFF, 0x8000)!);
                Add((byte)large.GetValue(new long[] { 0xFFFF, 0x7FFF })!);

                // [0x7FFF, 0x8000] and the element after it, to flattened int.MaxValue ([0xFFFE, 1]) and the one past it.
                Array.Copy(large, 0x7FFF * 0x8001 + 0x8000, large, int.MaxValue, 2);
                Add(large[0xFFFE, 1] + large[0xFFFE, 2] * 3);

                // From int.MaxValue on, the rest of the array.
                try
                {
                    Array.Clear(large, int.MaxValue, 0x10002);
                }
                catch (IndexOutOfRangeException)
                {
                    Add(17);
                }

                Array.Clear(large, int.MaxValue, 0x10001);
                Add(large[0xFFFF, 0x7FFF] + large[0xFFFF, 0x8000] + large[0xFFFE, 1] + large[0x7FFF, 0x8000] * 5);
                Array.Clear(large);
                Add(large[0x7FFF, 0x8000]);
                return checksum;
            }
        }
        """;
}

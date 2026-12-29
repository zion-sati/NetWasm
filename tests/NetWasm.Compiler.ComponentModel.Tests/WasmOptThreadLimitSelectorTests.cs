// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class WasmOptThreadLimitSelectorTests
{
    private const long Megabyte = 1024 * 1024;
    private const long Gigabyte = 1024 * Megabyte;

    // The module docs/gaps.md measured: 50 MB peaked at about 16 GB with 16 threads, 9 with 4 and 6 with 1.
    [Theory]
    [InlineData(64, null)]
    [InlineData(21, null)]
    [InlineData(16, 11)]
    [InlineData(9, 4)]
    [InlineData(6, 1)]
    [InlineData(1, 1)]
    [InlineData(0, 1)]
    public void ALargeModuleGetsTheThreadsMemoryAllows(long availableGigabytes, int? expected) =>
        Assert.Equal(expected, Selector(availableGigabytes * Gigabyte).SelectThreads(50 * Megabyte));

    [Theory]
    [InlineData(0L)]
    [InlineData(Megabyte - 1)]
    public void ASmallModuleGetsNoLimitAndMemoryIsNotRead(long bytes)
    {
        var memory = new FixedMemory(0);

        Assert.Null(new WasmOptThreadLimitSelector(memory, 16, null).SelectThreads(bytes));
        Assert.Equal(0, memory.Reads);
    }

    [Fact]
    public void TheUsersOwnThreadCountStands()
    {
        var memory = new FixedMemory(0);

        Assert.Null(new WasmOptThreadLimitSelector(memory, 16, "12").SelectThreads(50 * Megabyte));
        Assert.Equal(0, memory.Reads);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ABlankThreadCountIsNoChoice(string configured) =>
        Assert.Equal(1, new WasmOptThreadLimitSelector(new FixedMemory(0), 16, configured).SelectThreads(50 * Megabyte));

    [Fact]
    public void UnknownMemoryAndASingleCoreGetNoLimit()
    {
        Assert.Null(Selector(null).SelectThreads(50 * Megabyte));
        Assert.Null(new WasmOptThreadLimitSelector(new FixedMemory(0), 1, null).SelectThreads(50 * Megabyte));
    }

    [Fact]
    public void AModuleOfAnySizeIsAnswered() => Assert.Equal(1, Selector(Gigabyte).SelectThreads(uint.MaxValue));

    [Fact]
    public void InvalidInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmOptThreadLimitSelector(null!, 1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WasmOptThreadLimitSelector(new FixedMemory(0), 0, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => Selector(0).SelectThreads(-1));
    }

    [Fact]
    public void TheMachinesAvailableMemoryIsReadable()
    {
        var available = new AvailableMemoryReader().Read();

        Assert.NotNull(available);
        Assert.InRange(available.Value, 0, GC.GetGCMemoryInfo(GCKind.Any).TotalAvailableMemoryBytes);
    }

    private static WasmOptThreadLimitSelector Selector(long? available) => new(new FixedMemory(available), 16, null);

    private sealed class FixedMemory(long? available) : IAvailableMemoryReader
    {
        public int Reads { get; private set; }

        public long? Read()
        {
            Reads++;
            return available;
        }
    }
}

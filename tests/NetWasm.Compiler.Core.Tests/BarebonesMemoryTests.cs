// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

public sealed class BarebonesMemoryTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 16)]
    [InlineData(16, 16)]
    [InlineData(17, 32)]
    public void AFrameKeepsTheStackAligned(int size, int expected) => Assert.Equal(expected, BarebonesMemory.FrameSize(size));

    [Fact]
    public void AFrameLargerThanAnAddressIsRefused() => Assert.Throws<OverflowException>(() => BarebonesMemory.FrameSize(int.MaxValue));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(65536, 1)]
    [InlineData(65537, 2)]
    [InlineData(int.MaxValue, 32768)]
    public void TheMemoryHoldsEveryAddressBeforeItsEnd(int end, int expected) => Assert.Equal(expected, BarebonesMemory.Pages(end));

    [Fact]
    public void AnEndBeforeTheMemoryIsRefused() => Assert.Throws<ArgumentOutOfRangeException>(() => BarebonesMemory.Pages(-1));
}

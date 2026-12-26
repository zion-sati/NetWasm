// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Snapshots;

public sealed class WasmInitialMemoryEnlargerTests
{
    private static readonly byte[] Before = SnapshotModules.Section(SnapshotModules.TypeSection, 0);
    private static readonly byte[] After = SnapshotModules.Exports("first");

    private readonly WasmInitialMemoryEnlarger _enlarger = new();

    // Flags: 0 no maximum, 1 a maximum, 4 a 64-bit memory.
    [Theory]
    [InlineData(new byte[] { 1, 0, 3 }, 16u, new byte[] { 1, 0, 19 })]
    [InlineData(new byte[] { 1, 1, 3, 100 }, 97u, new byte[] { 1, 1, 100, 100 })]
    [InlineData(new byte[] { 1, 4, 3 }, 125u, new byte[] { 1, 4, 0x80, 1 })]
    [InlineData(new byte[] { 1, 5, 3, 0x80, 0x80, 8 }, 1u, new byte[] { 1, 5, 4, 0x80, 0x80, 8 })]
    public void OnlyTheMemorysMinimumChanges(byte[] memory, uint pages, byte[] enlarged) =>
        Assert.Equal(
            SnapshotModules.Module(Before, SnapshotModules.Section(SnapshotModules.MemorySection, enlarged), After),
            _enlarger.Enlarge(
                SnapshotModules.Module(Before, SnapshotModules.Section(SnapshotModules.MemorySection, memory), After), pages));

    [Theory]
    [InlineData(new byte[] { 1, 1, 3, 100 }, 98u)]
    [InlineData(new byte[] { 1, 0, 3 }, 65534u)]
    [InlineData(new byte[] { 1, 5, 3, 0x80, 0x80, 8 }, 65534u)]
    public void AMemoryThatMayNotStartThatLargeGivesNothing(byte[] memory, uint pages) =>
        Assert.Null(_enlarger.Enlarge(SnapshotModules.Module(SnapshotModules.Section(SnapshotModules.MemorySection, memory)), pages));

    [Fact]
    public void RejectsAModuleWithoutExactlyOneMemory()
    {
        Assert.Throws<CompilerException>(() => _enlarger.Enlarge(SnapshotModules.Module(Before), 16));
        Assert.Throws<CompilerException>(() => _enlarger.Enlarge(
            SnapshotModules.Module(SnapshotModules.Section(SnapshotModules.MemorySection, 2, 0, 1, 0, 1)), 16));
        Assert.Throws<ArgumentNullException>(() => _enlarger.Enlarge(null!, 16));
    }
}

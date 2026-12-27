// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmLinearMemoryReaderTests
{
    private static readonly byte[] Header = [0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00];

    [Theory]
    [InlineData(0x00, false, false)]
    [InlineData(0x01, false, false)]
    [InlineData(0x03, false, true)]
    [InlineData(0x04, true, false)]
    [InlineData(0x07, true, true)]
    public void AMemorysFlagsAreRead(byte flags, bool is64, bool shared)
    {
        // 130 pages.
        byte[] type = (flags & 1) == 0 ? [flags, 0x82, 1] : [flags, 0x82, 1, 0x82, 1];
        byte[] import = [1, .. Name("env"), .. Name("memory"), 2, .. type];

        Assert.Equal(new(is64, shared, 130 * 65536), Read([5, (byte)(1 + type.Length), 1, .. type]));
        Assert.Equal(new(is64, shared, 130 * 65536), Read([2, (byte)import.Length, .. import]));
    }

    [Fact]
    public void AModuleWithoutOneMemoryHasNone()
    {
        Assert.Null(Read([]));
        Assert.Null(Read([5, 5, 2, 0, 1, 0, 1]));
        // An imported table is none.
        byte[] import = [1, .. Name("env"), .. Name("table"), 1, FuncRef, 0, 1];
        Assert.Null(Read([2, (byte)import.Length, .. import]));
        Assert.Throws<ArgumentNullException>(() => new WasmLinearMemoryReader().Read(null!));
    }

    private static WasmLinearMemory? Read(byte[] sections) => new WasmLinearMemoryReader().Read([.. Header, .. sections]);
}

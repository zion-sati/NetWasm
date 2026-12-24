// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmBranchLabelsTests
{
    [Theory]
    [InlineData(new byte[] { 0x0C, 0x02 }, new uint[] { 2 })]
    [InlineData(new byte[] { 0x0D, 0xAC, 0x02 }, new uint[] { 300 })]
    [InlineData(new byte[] { 0xD5, 0x01 }, new uint[] { 1 })]
    [InlineData(new byte[] { 0xD6, 0x00 }, new uint[] { 0 })]
    [InlineData(new byte[] { 0x0E, 0x02, 0x05, 0x06, 0x07 }, new uint[] { 5, 6, 7 })]
    [InlineData(new byte[] { 0x0E, 0x00, 0x03 }, new uint[] { 3 })]
    public void EveryLabelABranchNamesIsAddedWithATablesDefaultLast(byte[] branch, uint[] expected)
    {
        var labels = new List<uint> { 9 };

        WasmBranchLabels.Read([0x01, .. branch, 0x0B], 1, labels);

        Assert.Equal([9, .. expected], labels);
    }

    [Fact]
    public void AnotherInstructionIsRejected()
    {
        Assert.Throws<ArgumentException>("position", () => WasmBranchLabels.Read([0x00, 0x1A, 0x0B], 1, []));
        Assert.Throws<ArgumentNullException>("labels", () => WasmBranchLabels.Read([0x00, 0x0C, 0, 0x0B], 1, null!));
    }
}

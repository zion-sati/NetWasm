// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Tests;

public sealed class BlockNumberingTests
{
    // At least half the indices below the largest are in the set, so a block is its own position.
    [Fact]
    public void ADenseSetsBlocksAreTheirOwnPositions()
    {
        var numbering = BlockNumbering.For([1, 3]);

        Assert.Equal(4, numbering.Count);
        Assert.Equal((1, 3), (numbering.Number(1), numbering.Number(3)));
        Assert.Equal((1, 3), (numbering.Block(1), numbering.Block(3)));
    }

    [Fact]
    public void ASparseSetsBlocksArePackedAndMappedBack()
    {
        var numbering = BlockNumbering.For([1, 4]);

        Assert.Equal(2, numbering.Count);
        Assert.Equal(1, numbering.Number(1) + numbering.Number(4));
        Assert.Equal((1, 4), (numbering.Block(numbering.Number(1)), numbering.Block(numbering.Number(4))));
    }

    [Fact]
    public void AnEmptySetHasNoPositions() => Assert.Equal(0, BlockNumbering.For([]).Count);
}

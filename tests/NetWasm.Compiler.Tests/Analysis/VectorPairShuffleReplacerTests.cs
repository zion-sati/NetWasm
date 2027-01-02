// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

public sealed class VectorPairShuffleReplacerTests
{
    private readonly VectorPairShuffleReplacer _replacer = new();

    [Fact]
    public void RejectsAMissingCall() => Assert.Throws<ArgumentNullException>(() => _replacer.Replace(null!, default));

    [Fact]
    public void IndicesOfTwoVectorsAreTheLanes()
    {
        var call = Op(CilOperation.Call) with { Offset = 5, NextOffset = 9 };
        var indices = new CilOperand.VectorBytes(0x1303120211011000, 0x1F0F1E0E1D0D1C0C);

        Assert.Equal(call with { Operation = CilOperation.ShufflePairConstant, Operand = indices }, _replacer.Replace(call, new(3, 1, indices)));
    }

    // 32 and 255, in the first lane and the last.
    [Theory]
    [InlineData(0x20L, 0L)]
    [InlineData(0xFFL, 0L)]
    [InlineData(0L, 0x2000000000000000L)]
    [InlineData(0L, -0x0100000000000000L)]
    public void AnIndexPastBothVectorsKeepsTheCall(long low, long high) =>
        Assert.Null(_replacer.Replace(Op(CilOperation.Call), new(3, 1, new(low, high))));
}

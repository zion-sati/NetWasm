// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

public sealed class OneVectorShuffleReplacerTests
{
    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new OneVectorShuffleReplacer(null!));
        Assert.Throws<ArgumentNullException>(() => new OneVectorShuffleReplacer(new Lanes()).Replace(null!, default));
    }

    // The composer's lanes for the shuffle's indices and lane size, where the call was.
    [Fact]
    public void ACallBecomesAShuffleConstantOfItsComposedLanes()
    {
        var call = Op(CilOperation.Call) with { Offset = 5, NextOffset = 9 };

        var replacement = new OneVectorShuffleReplacer(new Lanes()).Replace(call, new(3, 4, new(10, 20)));

        Assert.Equal(call with { Operation = CilOperation.ShuffleConstant, Operand = new CilOperand.VectorBytes(14, 20) }, replacement);
    }

    private sealed class Lanes : IShuffleLaneComposer
    {
        public CilOperand.VectorBytes Compose(CilOperand.VectorBytes indices, int laneSize) => new(indices.Low + laneSize, indices.High);
    }
}

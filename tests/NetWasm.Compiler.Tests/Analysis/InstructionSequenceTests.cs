// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class InstructionSequenceTests
{
    // nop; ldc 1; nop; nop; ldc 2; nop
    private static readonly InstructionSequence Sequence = new(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 1)
        .Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Nop).Build());

    [Theory]
    [InlineData(5, 0, 4)]
    [InlineData(4, 0, 1)]
    [InlineData(2, 0, 1)]
    [InlineData(1, 0, -1)]
    [InlineData(4, 2, 1)]
    [InlineData(4, 4, 3)]
    public void PreviousLooksPastNops(int index, int first, int previous) => Assert.Equal(previous, Sequence.Previous(index, first));

    [Theory]
    [InlineData(5, 4)]
    [InlineData(4, 1)]
    [InlineData(2, 1)]
    [InlineData(1, -1)]
    public void PreviousWithoutALimitStopsBeforeTheFirstInstruction(int index, int previous) =>
        Assert.Equal(previous, Sequence.Previous(index));

    [Theory]
    [InlineData(-1, 6, 1)]
    [InlineData(0, 6, 1)]
    [InlineData(1, 6, 4)]
    [InlineData(4, 6, 6)]
    [InlineData(1, 4, 4)]
    [InlineData(1, 3, 3)]
    [InlineData(1, 2, 2)]
    public void NextLooksPastNopsAndStopsAtTheLimit(int index, int last, int next) => Assert.Equal(next, Sequence.Next(index, last));

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, 4)]
    [InlineData(4, 6)]
    [InlineData(5, 6)]
    public void NextWithoutALimitStopsAtTheCountOfInstructions(int index, int next) => Assert.Equal(next, Sequence.Next(index));
}

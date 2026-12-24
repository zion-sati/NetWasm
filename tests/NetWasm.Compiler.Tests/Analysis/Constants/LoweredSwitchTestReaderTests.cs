// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// dup; ldc.i4 7; bne.un next; pop; br case: the first test is one no branch enters, a later one the test before it enters.
public sealed class LoweredSwitchTestReaderTests
{
    private static readonly LoweredSwitchTestReader Reader = new();

    [Theory]
    [InlineData(0, true, 7)]
    [InlineData(1, true, null)]
    [InlineData(0, false, null)]
    [InlineData(1, false, 7)]
    [InlineData(2, false, null)]
    public void ATestIsReadWhereOnlyItsChainEntersIt(int entries, bool first, int? value) =>
        Assert.Equal(value, Reader.Read(Test(), 0, new Dictionary<int, int> { [0] = entries }, first)?.Value);

    [Theory]
    [InlineData(0, CilOperation.LoadLocal)]
    [InlineData(1, CilOperation.LoadNull)]
    [InlineData(2, CilOperation.BranchIfEqual)]
    [InlineData(3, CilOperation.Nop)]
    [InlineData(4, CilOperation.Leave)]
    public void AnotherInstructionInItsPlaceIsNoTest(int at, CilOperation operation) =>
        Assert.Null(Read(Test().SetItem(at, Test()[at] with { Operation = operation })));

    [Fact]
    public void AMissBranchThatSkipsTheNextTestIsNoTest() =>
        Assert.Null(Read(Test().SetItem(2, Test()[2] with { Operand = new CilOperand.BranchTarget(9) })));

    [Fact]
    public void AChainCutShortIsNoTest() => Assert.Null(Read(Test()[..4]));

    private static LoweredSwitchTest? Read(ImmutableArray<CilInstruction> instructions) =>
        Reader.Read(instructions, 0, new Dictionary<int, int>(), first: true);

    private static ImmutableArray<CilInstruction> Test() =>
    [
        new(0, 1, CilOperation.Duplicate, new CilOperand.None()),
        new(1, 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
        new(2, 3, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(5)),
        new(3, 4, CilOperation.Pop, new CilOperand.None()),
        new(4, 5, CilOperation.Branch, new CilOperand.BranchTarget(20)),
    ];
}

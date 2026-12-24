// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class ConstantCountedLoopReaderTests
{
    // 0 ldc.i4 0; 1 stloc 0; 2 br 8; 3 nop; 4 ldloc 0; 5 ldc.i4 1; 6 add; 7 stloc 0; 8 ldloc 0; 9 ldc.i4 10; 10 blt 3; 11 ret
    private static readonly ImmutableArray<CilInstruction> Loop =
        IdempotentLoopFixture.Counted(code => code.Op(CilOperation.Nop)).Body.Instructions;

    [Fact]
    public void ALoopIsReadAtItsEntryJump()
    {
        Assert.Equal(new ConstantCountedLoop(2, 4, 8, 0), Read(Loop));
        Assert.All(Enumerable.Range(0, Loop.Length).Where(index => index != 2), index => Assert.Null(Read(Loop, index)));
    }

    // The last value the counter steps to is at most int.MaxValue.
    [Theory]
    [InlineData(int.MaxValue, 1, true)]
    [InlineData(int.MaxValue, 2, false)]
    [InlineData(int.MaxValue - 1, 2, true)]
    public void TheCounterCannotOverflow(int limit, int step, bool expected) =>
        Assert.Equal(expected, Read(Constant(Constant(Loop, 9, limit), 5, step)) is not null);

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    [InlineData(11, false)]
    public void TheBodyCertainlyRuns(int initial, bool expected) =>
        Assert.Equal(expected, Read(Constant(Loop, 0, initial)) is not null);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TheCounterCountsUp(int step) => Assert.Null(Read(Constant(Loop, 5, step)));

    // Each instruction of the shape replaced by another operation.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void AnotherOperationInTheShapeIsNoCountedLoop(int index) => Assert.Null(Read(With(Loop, index, CilOperation.Nop, new CilOperand.None())));

    // The initial store, the increment's read and its store of another local.
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(8)]
    public void EveryAccessIsTheCounters(int index) =>
        Assert.Null(Read(With(Loop, index, Loop[index].Operation, new CilOperand.Index(4))));

    [Fact]
    public void TheTestBranchesToTheBodysStart()
    {
        Assert.Null(Read(With(Loop, 10, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(4))));
        Assert.Null(Read(With(Loop, 10, CilOperation.BranchIfLessThanUnsigned, new CilOperand.BranchTarget(3))));
    }

    [Fact]
    public void TheJumpGoesPastABodyToATestSomethingFollows()
    {
        Assert.Null(Read(With(Loop, 2, CilOperation.Branch, new CilOperand.BranchTarget(100))));
        Assert.Null(Read(With(Loop, 2, CilOperation.Branch, new CilOperand.BranchTarget(7))));
        Assert.Null(Read(With(Loop, 2, CilOperation.Branch, new CilOperand.BranchTarget(9))));
        Assert.Null(Read(Loop.RemoveAt(11)));
        // An empty body: the increment starts the loop.
        Assert.Null(Read(IdempotentLoopFixture.Counted(code => code).Body.Instructions));
    }

    [Fact]
    public void AJumpWithNothingBeforeItIsNoLoop() =>
        Assert.Null(new ConstantCountedLoopReader().Read(Loop.RemoveAt(0),
            Enumerable.Range(0, 11).ToDictionary(index => Loop[index + 1].Offset), 1));

    [Fact]
    public void TheIndicesAreRequired() =>
        Assert.Throws<ArgumentNullException>("indices", () => new ConstantCountedLoopReader().Read(Loop, null!, 2));

    private static ConstantCountedLoop? Read(ImmutableArray<CilInstruction> instructions, int jump = 2) =>
        new ConstantCountedLoopReader().Read(instructions, IdempotentLoopFixture.Indices(IdempotentLoopFixture.Body(instructions)), jump);

    private static ImmutableArray<CilInstruction> Constant(ImmutableArray<CilInstruction> code, int index, int value) =>
        With(code, index, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static ImmutableArray<CilInstruction> With(ImmutableArray<CilInstruction> code, int index, CilOperation operation, CilOperand operand) =>
        code.SetItem(index, code[index] with { Operation = operation, Operand = operand });
}

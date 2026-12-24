// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class LoopBoundReaderTests
{
    private readonly LoopBoundReader _reader = new();

    private LoopTest? Read(params CilInstruction[] instructions) => _reader.Read(Numbered(instructions), 0, counter: 0);

    [Fact]
    public void ReadsAnArraysLengthAsTheBound()
    {
        var test = Read(
            Local(CilOperation.LoadLocal, 1), At(0, CilOperation.LoadArrayLength), At(0, CilOperation.ConvertInt32),
            Target(CilOperation.BranchIfLessThanSigned, 0));

        Assert.Equal(3, test!.Branch);
        Assert.Equal(
            [CilOperation.LoadLocal, CilOperation.LoadArrayLength, CilOperation.ConvertInt32],
            test.End.Select(instruction => instruction.Operation));
    }

    [Theory]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadLocal)]
    public void ReadsOneInstructionAsTheBound(CilOperation load)
    {
        var bound = load == CilOperation.LoadInt32 ? Constant(10) : Local(load, 1);

        var test = Read(bound, Target(CilOperation.BranchIfLessThanSigned, 0));

        Assert.Equal(1, test!.Branch);
        Assert.Equal(Shape(bound), Shape(Assert.Single(test.End)));
    }

    [Fact]
    public void ReadsAnInclusiveConstantAsOneMore()
    {
        var test = Read(Constant(9), Target(CilOperation.BranchIfLessThanOrEqualSigned, 0));

        Assert.Equal(1, test!.Branch);
        Assert.Equal(Shape(Constant(10)), Shape(Assert.Single(test.End)));
    }

    [Fact]
    public void DeclinesAnInclusiveBoundThatHasNoOneMore() =>
        Assert.Null(Read(Constant(int.MaxValue), Target(CilOperation.BranchIfLessThanOrEqualSigned, 0)));

    [Fact]
    public void DeclinesAnInclusiveBoundThatIsNotAConstant() =>
        Assert.Null(Read(Local(CilOperation.LoadLocal, 1), Target(CilOperation.BranchIfLessThanOrEqualSigned, 0)));

    // A constant operand that the load does not push as an int.
    [Fact]
    public void DeclinesAnInclusiveBoundThatIsNotAnIntLoad() =>
        Assert.Null(Read(
            At(0, CilOperation.LoadNull, new CilOperand.ConstantI4(1)),
            Target(CilOperation.BranchIfLessThanOrEqualSigned, 0)));

    [Fact]
    public void DeclinesAnotherComparison() =>
        Assert.Null(Read(Constant(10), Target(CilOperation.BranchIfGreaterThanSigned, 0)));

    [Fact]
    public void DeclinesTheCounterAsItsOwnBound() =>
        Assert.Null(Read(Local(CilOperation.LoadLocal, 0), Target(CilOperation.BranchIfLessThanSigned, 0)));

    [Fact]
    public void DeclinesABoundWithNothingAfterIt() => Assert.Null(Read(Constant(10)));

    [Fact]
    public void DeclinesALengthWithNoBranchAfterIt() =>
        Assert.Null(Read(
            Local(CilOperation.LoadLocal, 1), At(0, CilOperation.LoadArrayLength), At(0, CilOperation.ConvertInt32)));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void DeclinesALengthBoundThatIsNotWhole(int wrong)
    {
        CilInstruction[] instructions =
        [
            Local(CilOperation.LoadLocal, 1), At(0, CilOperation.LoadArrayLength), At(0, CilOperation.ConvertInt32),
            Target(CilOperation.BranchIfLessThanSigned, 0),
        ];
        instructions[wrong + 1] = At(0, CilOperation.Nop);

        Assert.Null(Read(instructions));
    }
}

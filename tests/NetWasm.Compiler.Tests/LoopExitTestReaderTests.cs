// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class LoopExitTestReaderTests
{
    // The operands the stub reports, so the test shows they are the reader's answer.
    private static readonly OperandPair Sentinel = new(41, 42);

    // Each two-operand branch, read as the comparison that keeps the loop going: its own when it branches back into the
    // loop, its negation when it branches out.
    [Theory]
    [InlineData(CilOperation.BranchIfEqual, "Equal", false, "NotEqual")]
    [InlineData(CilOperation.BranchIfNotEqual, "NotEqual", false, "Equal")]
    [InlineData(CilOperation.BranchIfLessThanSigned, "Less", false, "GreaterOrEqual")]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, "Less", true, "GreaterOrEqual")]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, "LessOrEqual", false, "Greater")]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, "LessOrEqual", true, "Greater")]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, "Greater", false, "LessOrEqual")]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, "Greater", true, "LessOrEqual")]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, "GreaterOrEqual", false, "Less")]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "GreaterOrEqual", true, "Less")]
    public void ATwoOperandBranchReadsItsRelation(CilOperation branch, string stays, bool comparesUnsigned, string leaves)
    {
        Assert.Equal(new LoopExitTest(Enum.Parse<ComparisonRelation>(stays), comparesUnsigned, Sentinel.Left, Sentinel.Right),
            Read(code => Operands(code).Branch(branch, "start"), branch, operandsEndBefore: 1));
        Assert.Equal(new LoopExitTest(Enum.Parse<ComparisonRelation>(leaves), comparesUnsigned, Sentinel.Left, Sentinel.Right),
            Read(code => Operands(code).Branch(branch, "done").Branch(CilOperation.Branch, "start"), branch, operandsEndBefore: 1));
    }

    // brtrue of a comparison stays on the comparison's relation, brfalse on its negation; leaving negates again.
    [Theory]
    [InlineData(CilOperation.CompareEqual, CilOperation.BranchIfTrue, false, "Equal", false)]
    [InlineData(CilOperation.CompareEqual, CilOperation.BranchIfFalse, false, "NotEqual", false)]
    [InlineData(CilOperation.CompareEqual, CilOperation.BranchIfTrue, true, "NotEqual", false)]
    [InlineData(CilOperation.CompareEqual, CilOperation.BranchIfFalse, true, "Equal", false)]
    [InlineData(CilOperation.CompareLessThanSigned, CilOperation.BranchIfTrue, false, "Less", false)]
    [InlineData(CilOperation.CompareLessThanUnsigned, CilOperation.BranchIfTrue, false, "Less", true)]
    [InlineData(CilOperation.CompareGreaterThanSigned, CilOperation.BranchIfTrue, false, "Greater", false)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, CilOperation.BranchIfFalse, false, "LessOrEqual", true)]
    public void ABranchOnAComparisonReadsTheComparison(CilOperation comparison, CilOperation branch, bool leave,
        string relation, bool comparesUnsigned)
    {
        var test = Read(code => leave
            ? Operands(code).Op(comparison).Branch(branch, "done").Branch(CilOperation.Branch, "start")
            : Operands(code).Op(comparison).Branch(branch, "start"), branch, operandsEndBefore: 2);

        Assert.Equal(new LoopExitTest(Enum.Parse<ComparisonRelation>(relation), comparesUnsigned, Sentinel.Left, Sentinel.Right), test);
    }

    // brtrue or brfalse of a value no comparison computes, such as an int local, tests it against zero: brtrue stays
    // while it is not zero, brfalse while it is, and leaving negates again. The test's one operand is the instruction
    // before the branch, and no operands are asked for.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue, false, "NotEqual")]
    [InlineData(CilOperation.BranchIfFalse, false, "Equal")]
    [InlineData(CilOperation.BranchIfTrue, true, "Equal")]
    [InlineData(CilOperation.BranchIfFalse, true, "NotEqual")]
    public void ABranchOnAnotherValueTestsItAgainstZero(CilOperation branch, bool leave, string relation)
    {
        var operands = new Pairs(Sentinel);
        var method = Method(code => leave
            ? code.Local(CilOperation.LoadLocal, 1).Branch(branch, "done").Branch(CilOperation.Branch, "start")
            : code.Local(CilOperation.LoadLocal, 1).Branch(branch, "start"));
        var block = Ending(method, branch);
        var end = method.BlockStarts[block] + method.Graph.Blocks[block].Instructions.Length - 1;

        Assert.Equal(new LoopExitTest(Enum.Parse<ComparisonRelation>(relation), false, end - 1, null),
            new LoopExitTestReader(operands).Read(method, LoopFixture.Loop(method).Blocks, block));
        Assert.Empty(operands.Asked);
    }

    // A block that holds only the branch tests a value it received from before it, which it cannot read: no test.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ABranchOnAValueFromBeforeItsBlockReadsNothing(CilOperation branch)
    {
        var operands = new Pairs(Sentinel);
        var method = Method(code => code.Local(CilOperation.LoadLocal, 1).Branch(CilOperation.Branch, "test").Label("test")
            .Branch(branch, "start"));

        Assert.Null(new LoopExitTestReader(operands).Read(method, LoopFixture.Loop(method).Blocks, Ending(method, branch)));
        Assert.Empty(operands.Asked);
    }

    // Operands that are not both in the block read no test.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoTestWithoutBothOperands(bool compared)
    {
        var branch = compared ? CilOperation.BranchIfTrue : CilOperation.BranchIfLessThanSigned;
        var method = Method(code => compared
            ? Operands(code).Op(CilOperation.CompareLessThanSigned).Branch(branch, "start")
            : Operands(code).Branch(branch, "start"));

        Assert.Null(new LoopExitTestReader(new Pairs(null)).Read(method, LoopFixture.Loop(method).Blocks, Ending(method, branch)));
    }

    // The reader is given exiting blocks, which have a successor in the loop and one outside and so end in a conditional
    // branch; a block that ends otherwise is a caller's error and fails loudly.
    [Fact]
    public void ABlockEndingInAnUnconditionalBranchIsRefused()
    {
        var method = Method(code => Operands(code).Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "done")
            .Branch(CilOperation.Branch, "start"));

        Assert.Throws<KeyNotFoundException>(() =>
            new LoopExitTestReader(new Pairs(Sentinel)).Read(method, LoopFixture.Loop(method).Blocks, Ending(method, CilOperation.Branch)));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var method = Method(code => Operands(code).Branch(CilOperation.BranchIfLessThanSigned, "start"));
        var reader = new LoopExitTestReader(new Pairs(Sentinel));

        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, LoopFixture.Loop(method).Blocks, 0));
        Assert.Throws<ArgumentNullException>(() => reader.Read(method, null!, 0));
        Assert.Throws<ArgumentNullException>(() => new LoopExitTestReader(null!));
    }

    // Reads the test of the block ending in the branch, checking the operands asked for end where the branch's or the
    // comparison's do: just before the last instruction, or before the comparison too.
    private static LoopExitTest? Read(Func<CilBuilder, CilBuilder> test, CilOperation branch, int operandsEndBefore)
    {
        var operands = new Pairs(Sentinel);
        var method = Method(test);
        var block = Ending(method, branch);

        var read = new LoopExitTestReader(operands).Read(method, LoopFixture.Loop(method).Blocks, block);

        var end = method.BlockStarts[block] + method.Graph.Blocks[block].Instructions.Length - 1;
        Assert.Equal(new[] { (method.BlockStarts[block], end - operandsEndBefore) }, operands.Asked);
        return read;
    }

    // i = 0; do { i++; test } while (...); return 0.
    private static LoopMethod Method(Func<CilBuilder, CilBuilder> test) => LoopFixture.Method(LoopFixture.Body(
        test(new CilBuilder().Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0).Label("start")
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0))
            .Label("done").Op(CilOperation.LoadInt32, 0).Return()));

    private static CilBuilder Operands(CilBuilder code) => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10);

    // The one block whose last instruction is the branch.
    private static int Ending(LoopMethod method, CilOperation branch) =>
        Enumerable.Range(0, method.Graph.Blocks.Length).Single(block => method.Graph.Blocks[block].Instructions[^1].Operation == branch);

    // Answers every question with the same pair, recording where it was asked.
    private sealed class Pairs(OperandPair? answer) : IOperandPairReader
    {
        public List<(int Start, int Last)> Asked { get; } = [];

        public OperandPair? Read(ImmutableArray<CilInstruction> instructions, int start, int last)
        {
            Asked.Add((start, last));
            return answer;
        }
    }
}

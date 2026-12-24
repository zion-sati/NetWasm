// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ThreeWayTests;

public sealed class ThreeWayTestDeciderTests
{
    private static readonly CilInstruction Source = new(20, 21, CilOperation.LoadLocal, new CilOperand.Index(7));
    private static readonly CilInstruction Left = new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0));
    private static readonly CilInstruction Right = new(2, 3, CilOperation.LoadArgument, new CilOperand.Index(1));
    private readonly ThreeWayTestDecider _decider = new(new IntegerComparisonOperationDecider());

    [Theory]
    [InlineData(CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned)]
    [InlineData(CilOperation.BranchIfFalse, CilOperation.BranchIfEqual, CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfTrue, CilOperation.BranchIfNotEqual, CilOperation.BranchIfNotEqual)]
    public void ABranchTestsTheValuesForItsOrderings(CilOperation use, CilOperation asSigned, CilOperation asUnsigned)
    {
        var target = new CilOperand.BranchTarget(40);

        Assert.Equal([At(Left), At(Right), new(20, 21, asSigned, target)], _decider.Decide(Test(use, 0, target), Comparison(false), Source));
        Assert.Equal([At(Left), At(Right), new(20, 21, asUnsigned, target)], _decider.Decide(Test(use, 0, target), Comparison(true), Source));
    }

    // Two orderings pass where the third fails, which one comparison and its negation test.
    [Theory]
    [InlineData(CilOperation.CompareLessThanSigned, 0, CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned, false)]
    [InlineData(CilOperation.CompareEqual, 0, CilOperation.CompareEqual, CilOperation.CompareEqual, false)]
    [InlineData(CilOperation.CompareGreaterThanSigned, 0, CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned, false)]
    [InlineData(CilOperation.CompareGreaterThanSigned, -1, CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned, true)]
    [InlineData(CilOperation.CompareLessThanSigned, 1, CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned, true)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, 0, CilOperation.CompareEqual, CilOperation.CompareEqual, true)]
    public void AComparisonTestsTheOneOrderingThatPassesOrFails(
        CilOperation use, int against, CilOperation asSigned, CilOperation asUnsigned, bool negated)
    {
        foreach (var (isUnsigned, compare) in new[] { (false, asSigned), (true, asUnsigned) })
        {
            CilInstruction[] expected = [At(Left), At(Right), new(20, 21, compare, new CilOperand.None())];
            CilInstruction[] negation = [new(20, 21, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), new(20, 21, CilOperation.CompareEqual, new CilOperand.None())];

            Assert.Equal(negated ? [.. expected, .. negation] : expected,
                _decider.Decide(Test(use, against, new CilOperand.None()), Comparison(isUnsigned), Source));
        }
    }

    [Fact]
    public void ATestEveryOrderingOrNoneTakesIsConstant()
    {
        var target = new CilOperand.BranchTarget(40);

        Assert.Equal([new(20, 21, CilOperation.Branch, target)], _decider.Decide(Test(CilOperation.BranchIfLessThanSigned, 2, target), Comparison(false), Source));
        Assert.Equal([new(20, 21, CilOperation.Nop, new CilOperand.None())], _decider.Decide(Test(CilOperation.BranchIfEqual, 2, target), Comparison(false), Source));
        Assert.Equal([new(20, 21, CilOperation.LoadInt32, new CilOperand.ConstantI4(1))], _decider.Decide(Test(CilOperation.CompareLessThanSigned, 2, new CilOperand.None()), Comparison(false), Source));
        Assert.Equal([new(20, 21, CilOperation.LoadInt32, new CilOperand.ConstantI4(0))], _decider.Decide(Test(CilOperation.CompareEqual, 2, new CilOperand.None()), Comparison(false), Source));
    }

    [Fact]
    public void ASelectKeepsItselfAfterItsCondition()
    {
        var test = Test(CilOperation.Select, 0, new CilOperand.None());

        var decided = _decider.Decide(test, Comparison(false), Source);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.CompareEqual, CilOperation.LoadInt32, CilOperation.CompareEqual, CilOperation.Select],
            decided.Select(instruction => instruction.Operation));
        Assert.Same(test.Use, decided[^1]);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var test = Test(CilOperation.Select, 0, new CilOperand.None());
        Assert.Throws<ArgumentNullException>(() => new ThreeWayTestDecider(null!));
        Assert.Throws<ArgumentNullException>(() => _decider.Decide(null!, Comparison(false), Source));
        Assert.Throws<ArgumentNullException>(() => _decider.Decide(test, null!, Source));
        Assert.Throws<ArgumentNullException>(() => _decider.Decide(test, Comparison(false), null!));
    }

    private static CilInstruction At(CilInstruction load) => load with { Offset = Source.Offset, NextOffset = Source.NextOffset };

    private static ThreeWayTest Test(CilOperation use, int against, CilOperand operand) => new(31, against, new(31, 32, use, operand));

    private static ThreeWayComparison Comparison(bool asUnsigned) => new(0, Left, Right, asUnsigned, [-1, 0, 1], [], false);
}

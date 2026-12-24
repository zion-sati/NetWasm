// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The shapes the branch-to-select rewriters share, over the entry stacks validated IL gives each instruction.
public sealed class BranchConditionTests
{
    private const CliValueKind I4 = CliValueKind.I4;
    private const CliValueKind I8 = CliValueKind.I8;
    private const CliValueKind N = CliValueKind.NativeInt;
    private const CliValueKind F4 = CliValueKind.F4;
    private const CliValueKind F8 = CliValueKind.F8;
    private const CliValueKind O = CliValueKind.ManagedReference;

    // A two-operand branch compares integers of one width (or int32 with a native int) or floats of one width; a
    // float and a double, two references, or a native int and a managed address are left as branches.
    [Theory]
    [InlineData(I4, I4, true)]
    [InlineData(I8, I8, true)]
    [InlineData(N, N, true)]
    [InlineData(I4, N, true)]
    [InlineData(N, I4, true)]
    [InlineData(F4, F4, true)]
    [InlineData(F8, F8, true)]
    [InlineData(F4, F8, false)]
    [InlineData(F8, F4, false)]
    [InlineData(O, O, false)]
    [InlineData(N, CliValueKind.ManagedAddress, false)]
    public void ATwoOperandBranchComparesNumbersOfOneKind(CliValueKind left, CliValueKind right, bool compared) =>
        Assert.Equal(compared, BranchCondition.Of(CilOperation.BranchIfEqual, [left, right]) is not null);

    // Each branch's comparison and whether it holds when the branch is taken; for floats the unsigned (unordered)
    // forms swap with the signed (ordered) ones when negated.
    [Theory]
    [InlineData(CilOperation.BranchIfEqual, false, CilOperation.CompareEqual, true)]
    [InlineData(CilOperation.BranchIfNotEqual, false, CilOperation.CompareEqual, false)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, false, CilOperation.CompareGreaterThanSigned, true)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, false, CilOperation.CompareGreaterThanUnsigned, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, false, CilOperation.CompareLessThanSigned, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, false, CilOperation.CompareLessThanUnsigned, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, false, CilOperation.CompareLessThanSigned, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, true, CilOperation.CompareLessThanUnsigned, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, false, CilOperation.CompareLessThanUnsigned, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, true, CilOperation.CompareLessThanSigned, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, false, CilOperation.CompareGreaterThanSigned, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, true, CilOperation.CompareGreaterThanUnsigned, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, false, CilOperation.CompareGreaterThanUnsigned, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, true, CilOperation.CompareGreaterThanSigned, false)]
    public void EachBranchHasItsComparison(CilOperation branch, bool floats, CilOperation compare, bool takenWhenTrue)
    {
        var condition = BranchCondition.Of(branch, floats ? [F8, F8] : [I4, I4])!;

        Assert.Equal((compare, takenWhenTrue, 2), (condition.Instructions.Single().Operation, condition.TakenWhenTrue,
            condition.Operands));
    }

    // brtrue and brfalse test an int32 as it is, and a wider integer against zero; a float or a reference is no
    // condition here.
    [Theory]
    [InlineData(I4, 0, true)]
    [InlineData(I8, 2, false)]
    [InlineData(N, 3, false)]
    public void ABooleanBranchTestsItsIntegerAgainstZero(CliValueKind kind, int instructions, bool takenWhenTrue)
    {
        var condition = BranchCondition.Of(CilOperation.BranchIfTrue, [kind])!;

        Assert.Equal((instructions, takenWhenTrue, 1), (condition.Instructions.Length, condition.TakenWhenTrue, condition.Operands));
        Assert.Null(BranchCondition.Of(CilOperation.BranchIfFalse, [O]));
    }

    [Fact]
    public void OnlyAConditionalBranchToALaterInstructionIsForward()
    {
        CilInstruction At(CilOperation operation, CilOperand operand) => new(5, 6, operation, operand);

        Assert.True(BranchCondition.IsForward(At(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9))));
        Assert.True(BranchCondition.IsForward(At(CilOperation.BranchIfLessThanOrEqualUnsigned, new CilOperand.BranchTarget(9))));
        Assert.False(BranchCondition.IsForward(At(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5))));
        Assert.False(BranchCondition.IsForward(At(CilOperation.Branch, new CilOperand.BranchTarget(9))));
        Assert.False(BranchCondition.IsForward(At(CilOperation.BranchIfTrue, new CilOperand.None())));
    }
}

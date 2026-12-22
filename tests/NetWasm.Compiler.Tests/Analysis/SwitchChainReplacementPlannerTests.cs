// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.SwitchChainShapes;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class SwitchChainReplacementPlannerTests
{
    private static readonly CilInstruction FinalPop = Instruction(21, CilOperation.Pop, new CilOperand.None());
    private readonly SwitchChainReplacementPlanner _planner = new();

    // One target: the value is in range or it is not, and either way the final pop is not needed.
    [Fact]
    public void OneTargetChecksTheRangeAndBranchesPastTheFinalPop()
    {
        var plan = _planner.Plan(3, [100, 100, 100], [100], FinalPop, 4);

        ReplacementInstruction[] expected =
        [
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            new(CilOperation.BranchIfLessThanUnsigned, new CilOperand.BranchTarget(100)),
            new(CilOperation.Branch, new CilOperand.BranchTarget(FinalPop.NextOffset)),
        ];
        Assert.Equal(expected, plan.ToArray());
    }

    // Two targets: out of range reaches the final pop and the default; in range tests the case's bit of the mask, the
    // cases going to the first target set.
    [Fact]
    public void TwoTargetsTestABitOfAMaskThroughTheLocal()
    {
        var plan = _planner.Plan(4, [200, 100, 200, 100], [200, 100], FinalPop, 4);

        ReplacementInstruction[] expected =
        [
            new(CilOperation.Duplicate, new CilOperand.None()),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(4)),
            new(CilOperation.BranchIfGreaterThanOrEqualUnsigned, new CilOperand.BranchTarget(FinalPop.Offset)),
            new(CilOperation.ConvertInt32, new CilOperand.None()),
            new(CilOperation.StoreLocal, new CilOperand.Index(4)),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(0b0101)),
            new(CilOperation.LoadLocal, new CilOperand.Index(4)),
            new(CilOperation.ShiftRightUnsigned, new CilOperand.None()),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            new(CilOperation.BitwiseAnd, new CilOperand.None()),
            new(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(200)),
            new(CilOperation.Branch, new CilOperand.BranchTarget(100)),
        ];
        Assert.Equal(expected, plan.ToArray());
    }

    // The thirty-second case is the sign bit of the mask.
    [Theory]
    [InlineData(100, 200, int.MaxValue)]
    [InlineData(200, 100, int.MinValue)]
    public void ThirtyTwoCasesUseEveryBitOfTheMask(int first, int second, int mask)
    {
        int[] targets = [.. Enumerable.Range(0, 32).Select(index => index == 31 ? 200 : 100)];

        var plan = _planner.Plan(32, targets, [first, second], FinalPop, 0);

        Assert.Equal(new CilOperand.ConstantI4(mask), plan[5].Operand);
        Assert.Equal(new CilOperand.ConstantI4(32), plan[1].Operand);
    }

    [Fact]
    public void TheMaskHasABitForEveryCaseOfTheFirstTarget()
    {
        var plan = _planner.Plan(3, [100, 200, 200], [200, 100], FinalPop, 1);

        Assert.Equal(new CilOperand.ConstantI4(0b110), plan[5].Operand);
    }
}

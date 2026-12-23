// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ConstantBranchThreaderTests
{
    // `if (a || b)` with b folded to false: the arm that computed b carries 0 into the brtrue that tests the joined
    // value, so it goes on past that branch, and the arm that pushed 1 then meets the branch alone and folds.
    [Fact]
    public void AnArmCarryingAConstantGoesWhereTheBranchSendsIt()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
            Instruction(7, CilOperation.Return),
            Instruction(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(9)),
            Instruction(9, CilOperation.Return));

        var rewritten = new ConstantBranchThreader(new BranchTargetFinder()).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.Equal(new CilOperand.BranchTarget(6), rewritten.Instructions[3].Operand);
        Assert.Equal(body.Instructions.Skip(4), rewritten.Instructions.Skip(4));
        var folded = ConstantBranchFoldingFactory.Create(new ControlFlowGraphBuilderFactory().Create()).Rewrite(body);
        Assert.DoesNotContain(folded.Instructions, static instruction => instruction.Operation == CilOperation.BranchIfTrue &&
            instruction.Operand is CilOperand.BranchTarget { Offset: 8 } && instruction.Offset == 5);
    }

    // Which way the threaded br goes: a null or 0 takes a brfalse and passes a brtrue, any other int32 the reverse.
    [Theory]
    [InlineData(CilOperation.LoadNull, 0, CilOperation.BranchIfFalse, 6)]
    [InlineData(CilOperation.LoadNull, 0, CilOperation.BranchIfTrue, 4)]
    [InlineData(CilOperation.LoadInt32, -3, CilOperation.BranchIfFalse, 4)]
    [InlineData(CilOperation.LoadInt32, 0, CilOperation.BranchIfFalse, 6)]
    public void TheConstantDecidesTheBranch(CilOperation push, int value, CilOperation test, int target)
    {
        var body = Body(
            push == CilOperation.LoadNull
                ? Instruction(0, CilOperation.LoadNull)
                : Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.Return),
            Instruction(3, test, new CilOperand.BranchTarget(6)),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(5, CilOperation.Return),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            Instruction(7, CilOperation.Return));

        var rewritten = new ConstantBranchThreader(new BranchTargetFinder()).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(new CilOperand.BranchTarget(target), rewritten.Instructions[1].Operand);
    }

    // `if ((a ? b : null) == null) { try { } ... }`: the null arm would go on into the try, which only falling into it
    // enters, so it stays. An arm that goes to the brtrue's target does not enter the try.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void ABrIsNotSentIntoATry(int value, bool threaded)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.Return),
            Instruction(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
            Instruction(4, CilOperation.Leave, new CilOperand.BranchTarget(6)),
            Instruction(5, CilOperation.EndFinally),
            Instruction(6, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 4, 1, 5, 1, null, null)],
        };

        var rewritten = new ConstantBranchThreader(new BranchTargetFinder()).Rewrite(body);

        if (!threaded)
        {
            Assert.Same(body, rewritten);
            return;
        }
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(new CilOperand.BranchTarget(6), rewritten.Instructions[1].Operand);
    }

    // A br another branch also reaches (here with a 5 under the stack's top, not the 0 pushed before the br) stays.
    [Fact]
    public void ABrAnotherBranchReachesStays()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            Instruction(3, CilOperation.Pop),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(5, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            Instruction(6, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            Instruction(7, CilOperation.Return),
            Instruction(8, CilOperation.Return));

        Assert.Same(body, new ConstantBranchThreader(new BranchTargetFinder()).Rewrite(body));
    }

    // A br after a constant to anything but a conditional branch, and a br after no constant, stay.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BranchesThatDecideNothingStay(bool constant)
    {
        var body = Body(
            constant
                ? Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0))
                : Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.Return),
            constant
                ? Instruction(3, CilOperation.Return)
                : Instruction(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.Return),
            Instruction(5, CilOperation.Return));

        Assert.Same(body, new ConstantBranchThreader(new BranchTargetFinder()).Rewrite(body));
    }
}

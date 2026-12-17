// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ConstantJoinRewriterTests
{
    // `x is { Count: > 0 }` == false once the count folds to 0: both arms push 0 into the join, and the comparison after
    // it then folds to 1.
    [Fact]
    public void ArmsPushingTheSameConstantMeetTheCodeAfterTheJoin()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(6, CilOperation.CompareEqual),
            Instruction(7, CilOperation.Return));

        var rewritten = new ConstantJoinRewriter().Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.Equal(new CilOperand.BranchTarget(4), rewritten.Instructions[3].Operand);
        Assert.Equal(body.Instructions.Skip(4), rewritten.Instructions.Skip(4));
        var folded = ConstantBranchFoldingFactory.Create(new ControlFlowGraphBuilderFactory().Create()).Rewrite(body);
        Assert.Contains(folded.Instructions, static instruction =>
            instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 1 } });
        Assert.DoesNotContain(folded.Instructions, static instruction => instruction.Operation == CilOperation.CompareEqual);
    }

    // A null on every path is a constant too; each of several branches to the join moves.
    [Fact]
    public void EveryBranchOfANullJoinMoves()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
            Instruction(2, CilOperation.LoadNull),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(9)),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(5, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            Instruction(6, CilOperation.LoadNull),
            Instruction(7, CilOperation.Branch, new CilOperand.BranchTarget(9)),
            Instruction(8, CilOperation.LoadNull),
            Instruction(9, CilOperation.Return));

        var rewritten = new ConstantJoinRewriter().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Branch, CilOperation.Nop, CilOperation.Branch, CilOperation.LoadNull],
            rewritten.Instructions.Skip(2).Where(static (_, index) => index is 0 or 1 or 4 or 5 or 6)
                .Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.BranchTarget(8), rewritten.Instructions[3].Operand);
        Assert.Equal(new CilOperand.BranchTarget(8), rewritten.Instructions[7].Operand);
    }

    // The arms push different constants, or the join's own fall-in is no constant: nothing moves.
    [Theory]
    [InlineData(1, CilOperation.LoadInt32)]
    [InlineData(0, CilOperation.LoadArgument)]
    public void ArmsThatDisagreeStay(int other, CilOperation fallIn)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(4, fallIn, fallIn == CilOperation.LoadInt32 ? new CilOperand.ConstantI4(other) : new CilOperand.Index(0)),
            Instruction(5, CilOperation.Return));

        Assert.Same(body, new ConstantJoinRewriter().Rewrite(body));
    }

    // Another branch enters the br, so a path reaches it without the push before it; a conditional branch or a
    // region entry also reaches the join; a br opens the method with nothing before it; a br goes back to the first
    // instruction. None moves.
    [Fact]
    public void JoinsReachedOtherwiseStay()
    {
        var enteredBranch = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(5, CilOperation.Return));
        var conditional = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            Instruction(4, CilOperation.Nop),
            Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(6, CilOperation.Return));
        var region = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(3, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 3, 1, 3, 1, null, null)],
        };
        var first = Body(
            Instruction(0, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(2, CilOperation.Return));
        var loop = Body(
            Instruction(0, CilOperation.Nop),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(0)));

        foreach (var body in new[] { enteredBranch, conditional, region, first, loop })
        {
            Assert.Same(body, new ConstantJoinRewriter().Rewrite(body));
        }
    }

    // No br right after a constant push: nothing to look at.
    [Fact]
    public void BodyWithoutAPushedBranchStays()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(3, CilOperation.Return));

        Assert.Same(body, new ConstantJoinRewriter().Rewrite(body));
    }
}

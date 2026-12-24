// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ConstantSwitchRewriterTests
{
    // `switch (value) { case 0: return 10; case 1: return 11; case 2: return 12; } return 99;` as the decoder lowers it,
    // with the value pushed by the instructions given.
    private static CilMethodBody Switch(params CilInstruction[] value)
    {
        var at = value.Length;
        CilInstruction At(int index, CilOperation operation, CilOperand? operand = null) => Instruction(at + index, operation, operand);
        CilInstruction[] Test(int index, int caseOffset) =>
        [
            At(index * 5, CilOperation.Duplicate),
            At(index * 5 + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(index)),
            At(index * 5 + 2, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(at + index * 5 + 5)),
            At(index * 5 + 3, CilOperation.Pop),
            At(index * 5 + 4, CilOperation.Branch, new CilOperand.BranchTarget(at + caseOffset)),
        ];
        return Body([
            .. value,
            .. Test(0, 17), .. Test(1, 19), .. Test(2, 21),
            At(15, CilOperation.Pop), At(16, CilOperation.Branch, new CilOperand.BranchTarget(at + 23)),
            At(17, CilOperation.LoadInt32, new CilOperand.ConstantI4(10)), At(18, CilOperation.Return),
            At(19, CilOperation.LoadInt32, new CilOperand.ConstantI4(11)), At(20, CilOperation.Return),
            At(21, CilOperation.LoadInt32, new CilOperand.ConstantI4(12)), At(22, CilOperation.Return),
            At(23, CilOperation.LoadInt32, new CilOperand.ConstantI4(99)), At(24, CilOperation.Return),
        ]);
    }

    private static CilInstruction Constant(int offset, int value) =>
        Instruction(offset, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilOperation[] Operations(CilMethodBody body, int from, int count) =>
        [.. body.Instructions.Skip(from).Take(count).Select(static instruction => instruction.Operation)];

    // The tests before the value's branch on to the next, the value's own goes on to its case, and the tests after it
    // are left for the fold to drop.
    [Fact]
    public void ASwitchOnAConstantGoesToItsCase()
    {
        var body = Switch(Constant(0, 1));

        var rewritten = new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(body);

        Assert.Equal([CilOperation.Duplicate, CilOperation.Pop, CilOperation.Branch, CilOperation.Pop, CilOperation.Branch],
            Operations(rewritten, 1, 5));
        Assert.Equal(body.Instructions[3].Operand, rewritten.Instructions[3].Operand);
        Assert.Equal([CilOperation.Duplicate, CilOperation.Pop, CilOperation.Nop, CilOperation.Pop, CilOperation.Branch],
            Operations(rewritten, 6, 5));
        Assert.Equal(body.Instructions.Skip(11), rewritten.Instructions.Skip(11));
        Assert.Same(rewritten, new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(rewritten));
    }

    // A value no test has reaches the default.
    [Fact]
    public void AConstantNoCaseHasGoesToTheDefault()
    {
        var rewritten = new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(Switch(Constant(0, 7)));

        foreach (var test in new[] { 1, 6, 11 })
        {
            Assert.Equal([CilOperation.Pop, CilOperation.Branch], Operations(rewritten, test + 1, 2));
        }
    }

    // Through the whole fold only the case's constant and return stay reachable, and the switch whose lowest case is not
    // 0 (`value - n` before the chain) folds as well once the subtraction is a constant.
    [Fact]
    public void TheFoldKeepsOnlyTheCase()
    {
        var fold = ConstantBranchFoldingFactory.Create(new ControlFlowGraphBuilderFactory().Create());

        var direct = fold.Rewrite(Switch(Constant(0, 2)));
        var shifted = fold.Rewrite(Switch(Constant(0, 5), Constant(1, 3), Instruction(2, CilOperation.Subtract)));

        foreach (var (folded, at) in new[] { (direct, 1), (shifted, 3) })
        {
            var live = folded.Instructions.Where(static instruction =>
                instruction.Operation is CilOperation.LoadInt32 or CilOperation.Return).ToArray();
            Assert.Contains(live, instruction => instruction.Offset == at + 21);
            Assert.DoesNotContain(live, instruction => instruction.Offset is var offset &&
                (offset == at + 17 || offset == at + 19 || offset == at + 23));
        }
    }

    // A chain another branch enters may see any value from there on, so it is read only up to that test; so is a test
    // whose failure goes anywhere but the next, which another branch alone may then enter; and a value that is not a
    // constant, or a constant no chain follows, changes nothing.
    [Fact]
    public void ATestAnotherBranchEntersEndsTheChain()
    {
        var entered = Switch(Constant(0, 2));
        entered = entered with
        {
            Instructions = [.. entered.Instructions.Select(static instruction => instruction.Offset == 24
                ? instruction with { Operation = CilOperation.BranchIfTrue, Operand = new CilOperand.BranchTarget(6) }
                : instruction)],
        };
        var skipping = Switch(Constant(0, 1));
        skipping = skipping with
        {
            Instructions = [.. skipping.Instructions.Select(static instruction => instruction.Offset switch
            {
                3 => instruction with { Operand = new CilOperand.BranchTarget(11) },
                24 => instruction with { Operation = CilOperation.BranchIfTrue, Operand = new CilOperand.BranchTarget(6) },
                _ => instruction,
            })],
        };
        var notConstant = Switch(Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)));
        var noChain = Body(Constant(0, 1), Instruction(1, CilOperation.Duplicate), Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.Return));

        var rewritten = new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(entered);

        Assert.Equal([CilOperation.Pop, CilOperation.Branch], Operations(rewritten, 2, 2));
        Assert.Equal(entered.Instructions.Skip(6), rewritten.Instructions.Skip(6));
        Assert.Same(skipping, new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(skipping));
        Assert.Same(notConstant, new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(notConstant));
        Assert.Same(noChain, new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(noChain));
        Assert.Throws<ArgumentNullException>(() => new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()).Rewrite(null!));
    }
}

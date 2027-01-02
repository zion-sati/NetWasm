// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// Each runner on its own: what it keeps of an instruction, what it leaves on the stack, and when it refuses (false) or
// leaves the instruction to the next one (null). Local 0 holds the state; a walk starts with `state` in it and `stack`.
public sealed class StateInstructionRunnerTests
{
    private static readonly StateOperationEvaluator Operations = new(new IntegerComparisonOperationDecider());
    private static readonly StateNumberWriter Numbers = new();
    private static readonly StateNumberEraser Erased = new();
    private static readonly StateAccessRunner Accesses = new(new SlotAccessReader(), Numbers, Erased);
    private static readonly KnownValueRunner Values = new(Numbers, Erased);
    private static readonly StateOperationRunner Arithmetic = new(Operations, Numbers, Erased);
    private static readonly StateBranchRunner Branches = new(Operations, Erased);
    private static readonly StateExitRunner Exits = new();
    private static readonly KeptInstructionRunner Others = new(new StackEffectResolver(OperandCalledMethodResolver.Instance));

    private static StateWalk Walk(int? state, params int?[] stack) => new([0], new(0, [state], [.. stack]));

    private static CilInstruction Op(CilOperation operation, CilOperand? operand = null) => new(10, 11, operation, operand ?? new CilOperand.None());

    private static CilInstruction Index(CilOperation operation, int index) => Op(operation, new CilOperand.Index(index));

    private static CilInstruction Number(int number) => Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(number));

    private static CilInstruction Branch(CilOperation operation) => Op(operation, new CilOperand.BranchTarget(40));

    private static (CilOperation, int?)[] Kept(StateWalk walk) => [.. walk.Kept.OfType<CilInstruction>().Select(static instruction =>
        (instruction.Operation, (instruction.Operand as CilOperand.ConstantI4)?.Value))];

    [Fact]
    public void ALoadOfTheStateIsItsNumber()
    {
        var walk = Walk(7);

        Assert.True(Accesses.Run(walk, Index(CilOperation.LoadLocal, 0)));
        Assert.Equal(new StateValue(7, FromState: true, Pushed: 0), Assert.Single(walk.Stack));
        Assert.Equal([(CilOperation.LoadInt32, 7)], Kept(walk));
    }

    [Fact]
    public void AStoreOfTheStateOnlyChangesWhatItHolds()
    {
        var walk = Walk(7);

        Assert.True(Values.Run(walk, Number(3)));
        Assert.True(Accesses.Run(walk, Index(CilOperation.StoreLocal, 0)));

        Assert.Empty(Kept(walk));
        Assert.Equal([3], walk.Values);
        Assert.Empty(walk.Stack);
    }

    [Fact]
    public void AnAccessRefusesAnUnknownStateAndLeavesOtherLocals()
    {
        Assert.False(Accesses.Run(Walk(null), Index(CilOperation.LoadLocal, 0)));
        Assert.False(Accesses.Run(Walk(1, [null]), Index(CilOperation.StoreLocal, 0)));
        Assert.Null(Accesses.Run(Walk(1), Index(CilOperation.LoadLocal, 1)));
        Assert.Null(Accesses.Run(Walk(1), Index(CilOperation.LoadArgument, 0)));
        Assert.Null(Accesses.Run(Walk(1), Op(CilOperation.Nop)));
    }

    [Fact]
    public void AKnownValueIsCopiedAndDroppedWithoutDupAndPop()
    {
        var walk = Walk(1, 5);

        Assert.True(Values.Run(walk, Op(CilOperation.Duplicate)));
        Assert.True(Values.Run(walk, Op(CilOperation.Pop)));
        Assert.True(Values.Run(walk, Op(CilOperation.Pop)));
        Assert.Empty(walk.Stack);
        Assert.Empty(Kept(walk));

        Assert.Null(Values.Run(Walk(1, [null]), Op(CilOperation.Duplicate)));
        Assert.Null(Values.Run(Walk(1, [null]), Op(CilOperation.Pop)));
        Assert.Null(Values.Run(Walk(1), Op(CilOperation.Nop)));
    }

    [Fact]
    public void ArithmeticOnTheStateIsANumber()
    {
        var walk = Walk(1, 7);
        Values.Run(walk, Number(2));

        Assert.True(Arithmetic.Run(walk, Op(CilOperation.Subtract)));

        Assert.Equal((5, true), (walk.Stack.Peek().Number, Assert.Single(walk.Stack).FromState));
        Assert.Equal([(CilOperation.LoadInt32, 5)], Kept(walk));
    }

    [Fact]
    public void ArithmeticTheStateDoesNotSettleIsLeft()
    {
        var constants = Walk(1);
        Values.Run(constants, Number(2));
        Values.Run(constants, Number(3));

        Assert.Null(Arithmetic.Run(constants, Op(CilOperation.Add)));
        Assert.Null(Arithmetic.Run(Walk(1, null, 4), Op(CilOperation.Add)));
        Assert.Null(Arithmetic.Run(Walk(1, 4, null), Op(CilOperation.Add)));
        Assert.Null(Arithmetic.Run(Walk(1, 4, 5), Op(CilOperation.Multiply)));
        Assert.Null(Arithmetic.Run(Walk(1, 4, 5), Branch(CilOperation.BranchIfEqual)));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, 1, null, 40)]
    [InlineData(CilOperation.BranchIfTrue, 0, null, 11)]
    [InlineData(CilOperation.BranchIfFalse, 0, null, 40)]
    [InlineData(CilOperation.BranchIfFalse, 6, null, 11)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 2, 3, 40)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 3, 2, 11)]
    public void ABranchOnTheStateGoesOneWay(CilOperation operation, int state, int? constant, int expected)
    {
        var walk = Walk(1, state);
        if (constant is { } number) Values.Run(walk, Number(number));

        Assert.True(Branches.Run(walk, Branch(operation)));

        Assert.True(walk.Decided);
        Assert.Equal(expected, walk.Next);
        Assert.Null(walk.Taken);
        Assert.Empty(Kept(walk));
    }

    [Fact]
    public void AnotherBranchStays()
    {
        var walk = Walk(1, [null]);

        Assert.True(Branches.Run(walk, Branch(CilOperation.BranchIfTrue)));

        Assert.Equal((40, 11, false), (walk.Taken, walk.Next, walk.Decided));
        Assert.Equal([(CilOperation.BranchIfTrue, null)], Kept(walk));
    }

    // Two constants are left to constant folding, and so are their pushes.
    [Fact]
    public void ABranchOnTwoOtherConstantsStays()
    {
        var walk = Walk(1);
        Values.Run(walk, Number(2));
        Values.Run(walk, Number(3));

        Assert.True(Branches.Run(walk, Branch(CilOperation.BranchIfEqual)));

        Assert.Equal(3, Kept(walk).Length);
    }

    // The state came in with the point, so nothing pushed it for a branch that stays.
    [Fact]
    public void ABranchThatWouldTakeAnUnpushedStateRefuses() =>
        Assert.False(Branches.Run(Walk(1, null, 4), Branch(CilOperation.BranchIfEqual)));

    [Fact]
    public void AJumpIsWhereTheBlockGoesOnAndALeaveStays()
    {
        var jump = Walk(1, 4);
        var leave = Walk(1, null, 4);

        Assert.True(Branches.Run(jump, Branch(CilOperation.Branch)));
        Assert.True(Branches.Run(leave, Branch(CilOperation.Leave)));

        Assert.Equal((null, 40, 0, 1), (jump.Taken, jump.Next, jump.Kept.Count, jump.Stack.Count));
        Assert.Equal((40, null, 1, 0), (leave.Taken, leave.Next, leave.Kept.Count, leave.Stack.Count));
        Assert.Null(Branches.Run(Walk(1), Op(CilOperation.Nop)));
    }

    [Theory]
    [InlineData(CilOperation.Return, true)]
    [InlineData(CilOperation.Throw, true)]
    [InlineData(CilOperation.EndFilter, true)]
    [InlineData(CilOperation.Return, false)]
    [InlineData(CilOperation.Rethrow, false)]
    [InlineData(CilOperation.EndFinally, false)]
    public void AnExitStaysWithTheValueItTakes(CilOperation operation, bool takes)
    {
        var walk = takes ? Walk(1, [null]) : Walk(1);

        Assert.True(Exits.Run(walk, Op(operation)));

        Assert.Empty(walk.Stack);
        Assert.Equal([(operation, null)], Kept(walk));
        if (takes) Assert.False(Exits.Run(Walk(1, 4), Op(operation)));
        Assert.Null(Exits.Run(Walk(1), Op(CilOperation.Nop)));
    }

    [Fact]
    public void AnyOtherInstructionTakesThePushedNumbers()
    {
        var walk = Walk(6);
        Accesses.Run(walk, Index(CilOperation.LoadLocal, 0));
        Values.Run(walk, Number(3));

        Assert.True(Others.Run(walk, Op(CilOperation.Multiply)));

        Assert.Null(Assert.Single(walk.Stack).Number);
        Assert.Equal([(CilOperation.LoadInt32, 6), (CilOperation.LoadInt32, 3), (CilOperation.Multiply, null)], Kept(walk));
        Assert.False(Others.Run(Walk(1, 4), Op(CilOperation.Pop)));
        Assert.False(Others.Run(Walk(1), Op(CilOperation.Return)));
    }

    [Fact]
    public void NothingIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new StateAccessRunner(null!, Numbers, Erased));
        Assert.Throws<ArgumentNullException>(() => new StateAccessRunner(new SlotAccessReader(), null!, Erased));
        Assert.Throws<ArgumentNullException>(() => new StateAccessRunner(new SlotAccessReader(), Numbers, null!));
        Assert.Throws<ArgumentNullException>(() => new KnownValueRunner(null!, Erased));
        Assert.Throws<ArgumentNullException>(() => new KnownValueRunner(Numbers, null!));
        Assert.Throws<ArgumentNullException>(() => new StateOperationRunner(null!, Numbers, Erased));
        Assert.Throws<ArgumentNullException>(() => new StateOperationRunner(Operations, null!, Erased));
        Assert.Throws<ArgumentNullException>(() => new StateOperationRunner(Operations, Numbers, null!));
        Assert.Throws<ArgumentNullException>(() => new StateBranchRunner(null!, Erased));
        Assert.Throws<ArgumentNullException>(() => new StateBranchRunner(Operations, null!));
        Assert.Throws<ArgumentNullException>(() => Numbers.Write(null!, Number(1), 1, fromState: true));
        Assert.Throws<ArgumentNullException>(() => Numbers.Write(Walk(1), null!, 1, fromState: true));
        Assert.Throws<ArgumentNullException>(() => Erased.Erase(null!, default));
        Assert.Throws<ArgumentNullException>(() => new KeptInstructionRunner(null!));
        foreach (var runner in new IStateInstructionRunner[] { Accesses, Values, Arithmetic, Branches, Exits, Others })
        {
            Assert.Throws<ArgumentNullException>(() => runner.Run(null!, Op(CilOperation.Nop)));
        }
    }
}

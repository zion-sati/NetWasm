// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

public sealed class StateBlockEvaluatorTests
{
    private static readonly StateNumberEraser Erased = new();

    private static StateThreadedMethod Method(IntegerCode code)
    {
        var body = code.Zeroed(locals: 1);
        return new(StateMachines.Graph(body), [0], new SwitchCaseReader().Read(body.Instructions));
    }

    // The first runner that takes an instruction has it, and one that refuses ends the block.
    [Fact]
    public void EachInstructionGoesToTheFirstRunnerThatTakesIt()
    {
        var method = Method(new IntegerCode().Op(CilOperation.Nop).Ld(1).Op(CilOperation.Return));
        var seen = new List<string>();
        var first = new Runner("first", seen, static operation => operation == CilOperation.Nop ? true : null);
        var second = new Runner("second", seen, static _ => true);
        var refusing = new Runner("refusing", seen, static operation => operation != CilOperation.LoadInt32);

        Assert.NotNull(new StateBlockEvaluator([first, second], Erased).Evaluate(method, new(0, [null], [])));
        Assert.Equal(["first Nop", "first LoadInt32", "second LoadInt32", "first Return", "second Return"], seen);
        seen.Clear();
        Assert.Null(new StateBlockEvaluator([refusing], Erased).Evaluate(method, new(0, [null], [])));
        // Nor does the block run whose instruction no runner takes.
        Assert.Null(new StateBlockEvaluator([], Erased).Evaluate(method, new(0, [null], [])));
        Assert.Equal(["refusing Nop", "refusing LoadInt32"], seen);
    }

    [Fact]
    public void ABlockWithoutATransferGoesOnIntoTheNext()
    {
        var method = Method(new IntegerCode().Op(CilOperation.Nop).Label("next").Op(CilOperation.Nop).Go(CilOperation.Branch, "next"));
        var blocks = new StateBlockEvaluator([new Runner("all", [], static _ => true)], Erased);

        Assert.Equal(1, blocks.Evaluate(method, new(0, [null], []))!.Next);
        Assert.Null(blocks.Evaluate(method, new(1, [null], []))!.Next);
    }

    // The state on the stack crosses to the next block known and unpushed; another constant stays pushed.
    [Fact]
    public void TheStateCrossesToTheNextBlockUnpushed()
    {
        var method = Method(new IntegerCode().Ld(9).Load(0).Label("next").Go(CilOperation.Branch, "next"));
        var numbers = new StateNumberWriter();
        var blocks = new StateBlockEvaluator(
            [new StateAccessRunner(new SlotAccessReader(), numbers, Erased), new KnownValueRunner(numbers, Erased)], Erased);

        var step = blocks.Evaluate(method, new(0, [7], []))!;

        Assert.Equal(new CilOperand.ConstantI4(9), Assert.Single(step.Instructions).Operand);
        Assert.Equal([null, 7], step.Stack);
    }

    [Fact]
    public void AKnownStateGoesStraightToItsCase()
    {
        var method = Method(new IntegerCode()
            .Load(0).Go(CilOperation.Branch, "switch").Label("switch").Switch("case", "a", "b", "c").Ld(9).Op(CilOperation.Return)
            .Label("a").Ld(1).Op(CilOperation.Return).Label("b").Ld(2).Op(CilOperation.Return).Label("c").Ld(3).Op(CilOperation.Return));
        var inner = new Blocks();
        var cases = new SwitchCaseStateEvaluator(inner);
        int Block(int offset) => method.Graph.GetBlockAtOffset(offset).Index;
        var second = Block(2 + 5);

        // Case 2 from the first case and from the second; what is under the state stays.
        foreach (var block in new[] { Block(2), second })
        {
            var step = cases.Evaluate(method, new(block, [4], [null, 2]))!;
            Assert.Equal((24, null, true, 0), (step.Next, step.Taken, step.Decided, step.Instructions.Length));
            Assert.Equal([4], step.Values);
            Assert.Equal([null], step.Stack);
        }
        // A state with no case left, below, past and before: to the pop after the last case, which is still to run.
        foreach (var (block, state) in new[] { (Block(2), -1), (Block(2), 3), (second, 0) })
        {
            var step = cases.Evaluate(method, new(block, [4], [state]))!;
            Assert.Equal((17, true), (step.Next, step.Decided));
            Assert.Equal([state], step.Stack);
        }
        Assert.Equal(0, inner.Asked);
        // No case starts here, an unknown value, and nothing on the stack.
        cases.Evaluate(method, new(0, [4], [2]));
        cases.Evaluate(method, new(Block(2), [4], [null]));
        cases.Evaluate(method, new(Block(2), [4], []));
        Assert.Equal(3, inner.Asked);
    }

    [Fact]
    public void NothingIsNull()
    {
        var method = Method(new IntegerCode().Ld(1).Op(CilOperation.Return));
        Assert.Throws<ArgumentNullException>(() => new StateBlockEvaluator(null!, Erased));
        Assert.Throws<ArgumentNullException>(() => new StateBlockEvaluator([], null!));
        Assert.Throws<ArgumentNullException>(() => new SwitchCaseStateEvaluator(null!));
        foreach (var blocks in new IStateBlockEvaluator[] { new StateBlockEvaluator([], Erased), new SwitchCaseStateEvaluator(new Blocks()) })
        {
            Assert.Throws<ArgumentNullException>(() => blocks.Evaluate(null!, new(0, [], [])));
            Assert.Throws<ArgumentNullException>(() => blocks.Evaluate(method, null!));
        }
    }

    private sealed class Runner(string name, List<string> seen, Func<CilOperation, bool?> takes) : IStateInstructionRunner
    {
        public bool? Run(StateWalk walk, CilInstruction instruction)
        {
            seen.Add($"{name} {instruction.Operation}");
            return takes(instruction.Operation);
        }
    }

    private sealed class Blocks : IStateBlockEvaluator
    {
        public int Asked { get; private set; }

        public StateStep? Evaluate(StateThreadedMethod method, StatePoint point)
        {
            Asked++;
            return null;
        }
    }
}

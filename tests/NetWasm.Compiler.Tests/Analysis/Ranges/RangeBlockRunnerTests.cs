// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class RangeBlockRunnerTests
{
    // Each load pushes the value given for its argument; everything else is left alone.
    private sealed class Loads(params RangeValue[] arguments) : IRangeInstructionStepper
    {
        public List<int> Stepped { get; } = [];

        public void Step(CilInstruction instruction, RangeSlotsBuilder slots, ImmutableList<RangeValue>.Builder stack,
            ValidatedControlFlowGraph controlFlow, RangeSlotPlan plan)
        {
            Stepped.Add(instruction.Offset);
            if (instruction.Operation == CilOperation.LoadArgument)
                stack.Add(arguments[((CilOperand.Index)instruction.Operand).Value]);
        }
    }

    // Allows the edges it is told to, marking each it narrows.
    private sealed class Allows(params bool[] answers) : IBranchNarrower
    {
        public List<(string Values, RangeComparison Relation)> Asked { get; } = [];

        public bool Narrow(RangeSlotsBuilder slots, RangeValue[] compared, RangeComparison relation)
        {
            Asked.Add((Show(compared), relation));
            if (slots.Slots.Count > 0) slots[0] = R(Asked.Count, Asked.Count);
            return Asked.Count > answers.Length || answers[Asked.Count - 1];
        }
    }

    private static RangeRunRequest Request(CilMethodBody body, params int[] offsets)
    {
        var graph = Validated(body);
        return new(graph, new(0, [null]), graph.Graph.Blocks.ToDictionary(block => block.StartOffset, block => block.Index),
            offsets.ToHashSet(), []);
    }

    private static List<(int Successor, string Slots, string Stack)> Run(RangeBlockRunner runner, RangeRunRequest request,
        int block, params RangeValue[] stack) =>
        [.. runner.Run(request.ControlFlow.Graph.GetBlock(block), new([R(0, 9)], ImmutableList.CreateRange(stack)), request)
            .Select(edge => (edge.Successor, Show(edge.State.Slots), Show(edge.State.Stack)))];

    [Fact]
    public void RecordsTheStacksAskedForAndLeavesNoStateAfterAReturn()
    {
        var request = Request(Body([IntType], [], Code(CilOperation.LoadArgument, 0), Code(CilOperation.Pop), Code(CilOperation.Return)), 1, 2);
        var loads = new Loads(Value(4, 4));

        Assert.Empty(Run(new(loads, new Allows()), request, 0));
        Assert.Equal([0, 1], loads.Stepped);
        Assert.Equal("[4,4]", Show(request.Stacks[1]));
        Assert.Equal("[4,4]", Show(request.Stacks[2]));
        Assert.Equal([1, 2], request.Stacks.Keys.Order());
    }

    [Theory]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    public void LeavesNoStateAfterAnExit(CilOperation operation)
    {
        var request = Request(Body([], [], Code(CilOperation.Return)));
        var block = new BasicBlock(0, 0, [At(0, operation)]);

        Assert.Empty(new RangeBlockRunner(new Loads(), new Allows()).Run(block, new([], []), request));
    }

    [Fact]
    public void ABranchTakesItsStateToItsTargetAndALeaveEmptiesTheStack()
    {
        var request = Request(Body([], [], Jump(CilOperation.Branch, 1), Code(CilOperation.Return)));
        var runner = new RangeBlockRunner(new Loads(), new Allows());
        var branch = new BasicBlock(0, 0, [At(0, CilOperation.Branch, new CilOperand.BranchTarget(1))]);
        var leave = new BasicBlock(0, 0, [At(0, CilOperation.Leave, new CilOperand.BranchTarget(1))]);
        RangeState entry = new([R(0, 9)], [Value(1, 1)]);

        var taken = Assert.Single(runner.Run(branch, entry, request));
        var left = Assert.Single(runner.Run(leave, entry, request));

        Assert.Equal((1, "[0,9]", "[1,1]@-1"), (taken.Successor, Show(taken.State.Slots), Show(taken.State.Stack)));
        Assert.Equal((1, "[0,9]", ""), (left.Successor, Show(left.State.Slots), Show(left.State.Stack)));
    }

    [Fact]
    public void ABlockThatFallsThroughStepsItsLastInstructionToo()
    {
        var request = Request(Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.Branch, 2), Code(CilOperation.Pop), Code(CilOperation.Return)));
        var loads = new Loads(Value(4, 4));
        var block = new BasicBlock(3, 0, [At(0, CilOperation.LoadArgument, new CilOperand.Index(0))]);

        var next = Assert.Single(new RangeBlockRunner(loads, new Allows()).Run(block, new([], []), request));

        Assert.Equal((4, "[4,4]@-1"), (next.Successor, Show(next.State.Stack)));
        Assert.Equal([0], loads.Stepped);
    }

    private static CilMethodBody Conditional(CilOperation operation) => Body([IntType, IntType], [],
        Code(CilOperation.LoadArgument, 0), Code(CilOperation.LoadArgument, 1), Jump(operation, 4),
        Code(CilOperation.Return), Code(CilOperation.Return));

    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(false, true, 1)]
    [InlineData(true, false, 1)]
    public void AComparisonLeavesEachEdgeItCanTakeWithItsNarrowedSlots(bool taken, bool notTaken, int edges)
    {
        var allows = new Allows(taken, notTaken);
        var request = Request(Conditional(CilOperation.BranchIfLessThanSigned), 2);

        var states = Run(new(new Loads(Value(1, 1), Value(2, 2)), allows), request, 0, Value(9, 9));

        Assert.Equal(edges, states.Count);
        Assert.All(states, state => Assert.Equal("[9,9]@-1", state.Stack));
        Assert.Equal([("[1,1]@-1 [2,2]@-1", RangeComparison.Less), ("[1,1]@-1 [2,2]@-1", RangeComparison.GreaterOrEqual)], allows.Asked);
        Assert.Equal("[9,9] [1,1] [2,2]", Show(request.Stacks[2]));
    }

    [Fact]
    public void ABranchOnAComparisonsResultAlsoNarrowsWhatItCompared()
    {
        var test = new ComparisonTest(RangeComparison.Less, Value(5, 5), Value(6, 6));
        var body = Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 3), Code(CilOperation.Return), Code(CilOperation.Return));
        var allows = new Allows();

        var states = Run(new(new Loads(Value(0, 1, test: test)), allows), Request(body), 0);

        Assert.Equal(2, states.Count);
        Assert.Equal(
            [("[0,1]@-1", RangeComparison.NotEqual), ("[5,5]@-1 [6,6]@-1", RangeComparison.Less),
             ("[0,1]@-1", RangeComparison.Equal), ("[5,5]@-1 [6,6]@-1", RangeComparison.GreaterOrEqual)],
            allows.Asked);
        Assert.Equal(["[2,2]", "[4,4]"], states.Select(state => state.Slots));
    }

    // Each edge narrows the slots as the block's instructions left them: neither as the block began nor as the other edge's
    // comparison narrowed them.
    [Fact]
    public void EachEdgeNarrowsTheSlotsTheBlockLeft()
    {
        var narrower = new Follows();

        var states = Run(new(new Stores(), narrower), Request(Conditional(CilOperation.BranchIfLessThanSigned)), 0);

        Assert.Equal(["[7,7]", "[7,7]"], narrower.Given);
        Assert.Equal(["[1,1]", "[2,2]"], states.Select(state => state.Slots));
    }

    // Each load leaves 7 in the slot, and a value on the stack.
    private sealed class Stores : IRangeInstructionStepper
    {
        public void Step(CilInstruction instruction, RangeSlotsBuilder slots, ImmutableList<RangeValue>.Builder stack,
            ValidatedControlFlowGraph controlFlow, RangeSlotPlan plan)
        {
            slots[0] = R(7, 7);
            stack.Add(Value(0, 0));
        }
    }

    private sealed class Follows : IBranchNarrower
    {
        public List<string> Given { get; } = [];

        public bool Narrow(RangeSlotsBuilder slots, RangeValue[] compared, RangeComparison relation)
        {
            Given.Add(Show(slots.Slots));
            slots[0] = R(Given.Count, Given.Count);
            return true;
        }
    }

    // Takes the sum of the slot the block began with for that of another, and keeps it on every way out.
    private sealed class Sums : IRangeInstructionStepper
    {
        public void Step(CilInstruction instruction, RangeSlotsBuilder slots, ImmutableList<RangeValue>.Builder stack,
            ValidatedControlFlowGraph controlFlow, RangeSlotPlan plan)
        {
            if (slots.Sums[1] is { } sum) slots.Sums = SlotSums.None.Stored(2, sum);
            if (instruction.Operation == CilOperation.LoadArgument) stack.Add(Value(0, 0));
        }
    }

    [Theory]
    [InlineData(CilOperation.Branch, 0, 1)]
    [InlineData(CilOperation.Leave, 0, 1)]
    [InlineData(CilOperation.Nop, 0, 1)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 2, 2)]
    public void EachWayOutKnowsTheSumsTheBlockLeft(CilOperation operation, int loads, int ways)
    {
        var request = Request(Conditional(CilOperation.BranchIfEqual));
        var target = request.ControlFlow.Graph.Blocks[^1].StartOffset;
        CilInstruction[] code = [.. Enumerable.Range(0, loads + 1).Select(index => At(index, CilOperation.LoadArgument, new CilOperand.Index(0))),
            At(loads + 1, operation, new CilOperand.BranchTarget(target))];
        var entry = new RangeState([R(0, 9)], []) { Sums = SlotSums.None.Stored(1, new(0, 5)) };

        var states = new RangeBlockRunner(new Sums(), new Allows())
            .Run(new BasicBlock(0, 0, [.. code]), entry, request).ToArray();

        Assert.Equal(ways, states.Length);
        Assert.All(states, state => Assert.Equal(new SlotSum(0, 5), state.State.Sums[2]));
    }

    [Fact]
    public void AnEdgeWhoseComparisonCannotHoldIsLeftOut()
    {
        var test = new ComparisonTest(RangeComparison.Less, Value(5, 5), Value(6, 6));
        var body = Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 3), Code(CilOperation.Return), Code(CilOperation.Return));

        Assert.Single(Run(new(new Loads(Value(0, 1, test: test)), new Allows(true, false)), Request(body), 0));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RangeBlockRunner(null!, new Allows()));
        Assert.Throws<ArgumentNullException>(() => new RangeBlockRunner(new Loads(), null!));
    }
}

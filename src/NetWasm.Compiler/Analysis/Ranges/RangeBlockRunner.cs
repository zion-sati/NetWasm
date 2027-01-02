// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class RangeBlockRunner(IRangeInstructionStepper stepper, IBranchNarrower narrower) : IRangeBlockRunner
{
    private readonly IRangeInstructionStepper _stepper = stepper ?? throw new ArgumentNullException(nameof(stepper));
    private readonly IBranchNarrower _narrower = narrower ?? throw new ArgumentNullException(nameof(narrower));

    public IEnumerable<(int Successor, RangeState State)> Run(BasicBlock block, RangeState entry, RangeRunRequest request)
    {
        var (controlFlow, plan) = (request.ControlFlow, request.Slots);
        var slots = new RangeSlotsBuilder(entry.Slots) { Sums = entry.Sums };
        var stack = entry.Stack.ToBuilder();
        foreach (var instruction in block.Instructions.Take(block.Instructions.Length - 1))
        {
            Record(instruction, stack, request);
            _stepper.Step(instruction, slots, stack, controlFlow, plan);
        }
        var terminator = block.Instructions[^1];
        Record(terminator, stack, request);
        switch (terminator.Operation)
        {
            case CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter:
                yield break;
            case CilOperation.Branch:
                yield return (Target(terminator, request), After(slots, stack.ToImmutable()));
                yield break;
            case CilOperation.Leave:
                yield return (Target(terminator, request), After(slots, []));
                yield break;
        }
        if (RangeComparisons.Of(terminator.Operation, true) is not { } taken)
        {
            _stepper.Step(terminator, slots, stack, controlFlow, plan);
            yield return (block.Index + 1, After(slots, stack.ToImmutable()));
            yield break;
        }
        var operands = terminator.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ? 1 : 2;
        var compared = stack.Skip(stack.Count - operands).ToArray();
        stack.RemoveRange(stack.Count - operands, operands);
        var rest = stack.ToImmutable();
        foreach (var (successor, relation) in new[]
                 {
                     (Target(terminator, request), taken),
                     (block.Index + 1, RangeComparisons.Of(terminator.Operation, false)!.Value),
                 })
        {
            var narrowed = new RangeSlotsBuilder(slots.Slots) { Sums = slots.Sums };
            // A branch on a comparison's result also narrows what it compared: nonzero is the comparison, zero its
            // opposite.
            if (_narrower.Narrow(narrowed, compared, relation) &&
                (compared is not [{ Test: { } test }] ||
                 _narrower.Narrow(narrowed, [test.Left, test.Right],
                     relation == RangeComparison.NotEqual ? test.Relation : RangeComparisons.Opposite(test.Relation))))
            {
                yield return (successor, After(narrowed, rest));
            }
        }
    }

    private static RangeState After(RangeSlotsBuilder slots, ImmutableList<RangeValue> stack) => new(slots.Slots, stack) { Sums = slots.Sums };

    private static int Target(CilInstruction instruction, RangeRunRequest request) =>
        request.BlocksByOffset[((CilOperand.BranchTarget)instruction.Operand).Offset];

    private static void Record(CilInstruction instruction, ImmutableList<RangeValue>.Builder stack, RangeRunRequest request)
    {
        if (!request.Offsets.Contains(instruction.Offset)) return;
        // A block reached on several paths records the last; its entry state by then holds every path.
        request.Stacks[instruction.Offset] = stack.Select(static value => value.Range).ToImmutableArray();
    }
}

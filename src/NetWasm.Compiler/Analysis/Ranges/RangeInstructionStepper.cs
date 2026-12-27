// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

// With declared ranges, a load or call of a narrow integer type pushes that type's values rather than its kind's, a
// load of a local or argument whose address the method takes among them.
internal sealed class RangeInstructionStepper(IStackEffectResolver effects, IDeclaredValueRanges declared,
    IRangeCalculator calculator, IIdentityOperandReader identities, IComparisonTestReader tests, ISlotSumReader sums) : IRangeInstructionStepper
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IDeclaredValueRanges _declared = declared ?? throw new ArgumentNullException(nameof(declared));
    private readonly IRangeCalculator _calculator = calculator ?? throw new ArgumentNullException(nameof(calculator));
    private readonly IIdentityOperandReader _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IComparisonTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly ISlotSumReader _sums = sums ?? throw new ArgumentNullException(nameof(sums));

    // What one instruction that is not a branch does to the slots and the stack.
    public void Step(CilInstruction instruction, RangeSlotsBuilder slots, ImmutableList<RangeValue>.Builder stack,
        ValidatedControlFlowGraph controlFlow, RangeSlotPlan plan)
    {
        var after = controlFlow.InstructionEntryStacks.GetValueOrDefault(instruction.NextOffset);
        var kind = after.IsDefaultOrEmpty ? CliValueKind.Unknown : after[^1];
        switch (instruction.Operation)
        {
            case CilOperation.Nop or CilOperation.Constrained or CilOperation.Readonly or CilOperation.Volatile or
                CilOperation.Unaligned:
                return;
            case CilOperation.LoadInt32:
                stack.Add(new(Single(((CilOperand.ConstantI4)instruction.Operand).Value), -1));
                return;
            case CilOperation.LoadInt64:
                stack.Add(new(Single(((CilOperand.ConstantI8)instruction.Operand).Value), -1));
                return;
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                var loaded = Slot(instruction, plan.Arguments);
                stack.Add(new(slots[loaded] ?? _declared.Of(controlFlow.Graph.MethodBody, instruction) ?? IntegerRange.Of(kind),
                    loaded));
                return;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                var stored = Slot(instruction, plan.Arguments);
                var value = RangeStacks.Pop(stack);
                if (plan.Bounds[stored] is { } range)
                {
                    var fits = value.Range is { } known && known.Within(range);
                    slots[stored] = fits ? value.Range : range;
                    // A store to a narrow slot keeps a value that fits.
                    slots.Sums = slots.Sums.Stored(stored, fits ? value.Sum : null);
                }
                // The slot no longer holds what was loaded from it or added to, or what a comparison still on the stack compared.
                for (var index = 0; index < stack.Count; index++)
                {
                    if (stack[index].Slot == stored) stack[index] = stack[index] with { Slot = -1 };
                    if (stack[index].Sum?.Slot == stored) stack[index] = stack[index] with { Sum = null };
                    if (stack[index].Test is { } test && (test.Left.Reads(stored) || test.Right.Reads(stored)))
                    {
                        stack[index] = stack[index] with { Test = null };
                    }
                }
                return;
            case CilOperation.Duplicate:
                stack.Add(stack[^1]);
                return;
        }
        if (_identities.Read(instruction.Operation, stack) is { } kept)
        {
            stack.RemoveRange(stack.Count - 2, 2);
            stack.Add(kept);
            return;
        }
        var compared = _tests.Read(instruction.Operation, stack);
        var sum = _sums.Read(instruction.Operation, stack, kind);
        if (_calculator.Calculate(instruction, stack, kind, controlFlow) is { } computed)
        {
            stack.Add(new(computed, -1, compared, sum));
            return;
        }
        // Anything else leaves values of their types, or, when its effect is unknown, the stack the next instruction
        // starts with.
        if (_effects.Resolve(instruction) is { } effect)
        {
            stack.RemoveRange(stack.Count - effect.Pops, effect.Pops);
            if (effect.Pushes > 0)
            {
                stack.Add(new(_declared.Of(controlFlow.Graph.MethodBody, instruction) ?? IntegerRange.Of(kind), -1));
            }
            return;
        }
        stack.Clear();
        if (!after.IsDefault) stack.AddRange(after.Select(static kind => new RangeValue(IntegerRange.Of(kind), -1)));
    }
    private static IntegerRange Single(Int128 value) => new(value, value);

    private static int Slot(CilInstruction instruction, int arguments) =>
        ((CilOperand.Index)instruction.Operand).Value +
        (instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal ? arguments : 0);
}

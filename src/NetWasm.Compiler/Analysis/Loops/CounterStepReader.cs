// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

// The local or argument a step reads, and the step: +1 or -1.
internal readonly record struct CounterStep(Slot Slot, int Step);

internal interface ICounterStepReader
{
    // The local or argument whose value plus or minus one the store at instructions[store] stores, with that step, the
    // addition or subtraction the store's value's producer in its block and its operands at or after start; null for any
    // other value.
    CounterStep? Read(StackSlotProducers producers, int start, int store);
}

// `slot + 1`, `1 + slot` or `slot - 1`, where one is 1 or -1 of either width, an ldc.i4 widened or not, and slot a
// loaded local or argument. Other code may run between the step and its store, as when a self tail call stores its
// arguments right to left after computing them all; the counter is stored once per iteration, so that code leaves it
// alone. The producer comes from the body's producer table, so a test of each of many counters costs no walk back.
internal sealed class CounterStepReader(IOperandPairReader operands, IIntegerConstantReader constants, ISlotAccessReader slots)
    : ICounterStepReader
{
    private readonly IOperandPairReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));
    private readonly IIntegerConstantReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public CounterStep? Read(StackSlotProducers producers, int start, int store)
    {
        ArgumentNullException.ThrowIfNull(producers);
        var instructions = producers.Body.Instructions;
        if (producers.Top(store) is not { } step) return null;
        var operation = instructions[step].Operation;
        if (operation is not (CilOperation.Add or CilOperation.Subtract) ||
            _operands.Read(instructions, start, step - 1) is not { } pair)
        {
            return null;
        }
        if (Loaded(instructions[pair.Left]) is { } left && Unit(instructions, pair.Right) is { } right)
        {
            return new(left, operation == CilOperation.Add ? right : -right);
        }
        return operation == CilOperation.Add && Unit(instructions, pair.Left) is { } unit && Loaded(instructions[pair.Right]) is { } slot
            ? new(slot, unit)
            : null;
    }

    private Slot? Loaded(CilInstruction instruction) =>
        _slots.Read(instruction) is { Kind: SlotAccessKind.Load, Slot: var slot } ? slot : null;

    private int? Unit(ImmutableArray<CilInstruction> instructions, int last) =>
        _constants.Read(instructions, last)?.Value switch { 1 => 1, -1 => -1, _ => null };
}

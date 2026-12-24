// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// An instruction not read here takes its values where the flow does not follow them, as a call does, so the objects among
// them are let go. A comparison only looks at the reference, and so does a branch on it.
internal sealed class FreshObjectTransfer(
    ISlotAccessReader slots,
    IStackEffectResolver effects,
    IFreshObjectCreator creator,
    IFreshFieldStateReader fieldReader,
    IFreshFieldWriter fieldWriter,
    IFreshSlotWriter slotWriter,
    IFreshObjectDropper dropper) : IFreshObjectTransfer
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IFreshObjectCreator _creator = creator ?? throw new ArgumentNullException(nameof(creator));
    private readonly IFreshFieldStateReader _fieldReader = fieldReader ?? throw new ArgumentNullException(nameof(fieldReader));
    private readonly IFreshFieldWriter _fieldWriter = fieldWriter ?? throw new ArgumentNullException(nameof(fieldWriter));
    private readonly IFreshSlotWriter _slotWriter = slotWriter ?? throw new ArgumentNullException(nameof(slotWriter));
    private readonly IFreshObjectDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));

    public FreshObjectState Step(FreshObjectMethod method, FreshObjectState state, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(instruction);
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadNull:
                return Push(state, new FreshValue.Constant(instruction.Operation, instruction.Operand));
            case CilOperation.LoadLocal or CilOperation.LoadArgument when _slots.Read(instruction) is { Slot: var slot }:
                return Push(state, state.Slots.TryGetValue(slot, out var site) ? new FreshValue.Object(site)
                    : method.Exposed.Contains(slot) ? null
                    : new FreshValue.Copy(slot));
            case CilOperation.StoreLocal or CilOperation.StoreArgument when _slots.Read(instruction) is { Slot: var slot }:
                return _slotWriter.Write(method, state, slot);
            case CilOperation.Duplicate:
                state.Stack.Pop(out var top);
                return Push(state, top);
            case CilOperation.NewObject:
                return _creator.Create(method, state, instruction);
            case CilOperation.LoadField:
                var held = _fieldReader.Read(state, instruction);
                return Push(state with { Stack = state.Stack.Pop(out _) }, held);
            case CilOperation.StoreField:
                return _fieldWriter.Write(method, state, instruction);
            // It empties the stack, whose values nothing then reaches.
            case CilOperation.Leave:
                return state with { Stack = FreshStack.Empty };
            default:
                return Other(state, instruction);
        }
    }

    private FreshObjectState Other(FreshObjectState state, CilInstruction instruction)
    {
        var (pops, pushes) = _effects.Resolve(instruction) ?? CilStackEffects.OfControlTransfer(instruction) ?? (state.Stack.Depth, 0);
        var onlyLooks = instruction.Operation is CilOperation.Pop or CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanUnsigned or CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual;
        for (var pop = 0; pop < pops; pop++)
        {
            state = state with { Stack = state.Stack.Pop(out var taken) };
            if (!onlyLooks) state = _dropper.Drop(state, taken);
        }
        for (var push = 0; push < pushes; push++) state = Push(state, null);
        return state;
    }

    private static FreshObjectState Push(FreshObjectState state, FreshValue? value) => state with { Stack = state.Stack.Push(value) };
}

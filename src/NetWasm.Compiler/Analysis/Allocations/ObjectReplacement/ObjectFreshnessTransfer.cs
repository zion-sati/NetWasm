// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectFreshnessTransfer(IHandlerFreshnessRecorder handlers) : IObjectFreshnessTransfer
{
    private readonly IHandlerFreshnessRecorder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public ObjectFreshnessStep Transfer(ObjectReplacementMethod method, ObjectFreshnessFacts facts, ObjectFreshnessStates states,
        BasicBlock block, int[] state)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(state);
        var changed = false;
        var loadsStale = false;
        foreach (var instruction in block.Instructions)
        {
            changed |= _handlers.Record(method.Body, states, instruction.Offset, state);
            var index = method.Indices[instruction.Offset];
            if (facts.Loads.Contains(index))
            {
                loadsStale |= state[facts.Slots[((CilOperand.Index)instruction.Operand).Value]] == ObjectFreshnessStates.Stale;
            }
            else if (facts.AllocationStores.TryGetValue(index, out var store))
            {
                Array.Fill(state, ObjectFreshnessStates.Stale);
                state[facts.Slots[store.Local]] = store.Allocation;
            }
            else if (instruction.Operation == CilOperation.StoreLocal &&
                facts.Slots.TryGetValue(((CilOperand.Index)instruction.Operand).Value, out var target))
            {
                // A copy: the load before it reads one of the locals.
                state[target] = state[facts.Slots[((CilOperand.Index)method.Body.Instructions[index - 1].Operand).Value]];
            }
            changed |= _handlers.Record(method.Body, states, instruction.NextOffset, state);
        }
        return new(changed, loadsStale);
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining.Requests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;

// The locals of a body whose address the body takes only as the receiver of a value type's instance call, or to read,
// store or clear its fields in place (ldfld, stfld and initobj on the address), or drops, as an inlined call's null check
// does. While one of those calls stays a call the local lives in memory; once every one is inlined the local splits into
// plain locals, so the calls are weighed together (ManagedInliningRequest.ReceiverCalls).
internal sealed class ReceiverAddressedLocalFinder(IReceiverLocalReader receivers, ILoopConditionCallDecider loopConditions)
    : IReceiverAddressedLocalFinder
{
    private readonly IReceiverLocalReader _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly ILoopConditionCallDecider _loopConditions = loopConditions ?? throw new ArgumentNullException(nameof(loopConditions));

    public ImmutableDictionary<int, LocalReceiverCalls> Find(StackSlotProducers producers)
    {
        ArgumentNullException.ThrowIfNull(producers);
        var addresses = AddressesPassedOn(producers);
        if (addresses.Count == 0)
        {
            return ImmutableDictionary<int, LocalReceiverCalls>.Empty;
        }
        var instructions = producers.Body.Instructions;
        var loops = LoopSpans.Of(producers.Body);
        var calls = new Dictionary<int, List<LocalReceiverCall>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (index > 0 && instructions[index - 1].Operation == CilOperation.Constrained ||
                _receivers.Read(producers, index) is not { } local)
            {
                continue;
            }
            if (!calls.TryGetValue(local, out var received))
            {
                calls[local] = received = [];
            }
            received.Add(new(instructions[index], ((CilOperand.MethodInstance)instructions[index].Operand).Value)
            {
                InLoop = LoopSpans.Contain(loops, instructions[index].Offset),
                ConditionsLoop = _loopConditions.ConditionsLoop(producers.Body, loops, index),
            });
        }
        var locals = ImmutableDictionary.CreateBuilder<int, LocalReceiverCalls>();
        foreach (var (local, received) in calls)
        {
            if (received.Count == addresses[local])
            {
                locals[local] = new([.. received]);
            }
        }
        return locals.ToImmutable();
    }

    // The addresses taken of each local, less those a field access or initobj consumes in place or a pop drops.
    private static Dictionary<int, int> AddressesPassedOn(StackSlotProducers producers)
    {
        var instructions = producers.Body.Instructions;
        var addresses = new Dictionary<int, int>();
        foreach (var instruction in instructions)
        {
            if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
            {
                addresses[local] = addresses.GetValueOrDefault(local) + 1;
            }
        }
        if (addresses.Count == 0) return addresses;
        for (var index = 0; index < instructions.Length; index++)
        {
            // The address is the top operand of ldfld, initobj and pop, and the one below the value of stfld.
            var below = instructions[index].Operation switch
            {
                CilOperation.LoadField or CilOperation.InitializeObject or CilOperation.Pop => 1,
                CilOperation.StoreField => 2,
                _ => 0,
            };
            if (below > 0 && producers.Stacks.TryGetValue(instructions[index].Offset, out var entry) &&
                entry.Length >= below && producers.Find(index, entry.Length - below) is { } producer &&
                instructions[producer] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
            {
                addresses[local]--;
            }
        }
        return addresses;
    }
}

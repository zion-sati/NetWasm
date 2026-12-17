// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// The locals of a body whose address the body takes only as the receiver of a value type's instance call, or to read,
// store or clear its fields in place (ldfld, stfld and initobj on the address), by the calls that receive it. While one
// of those calls stays a call the local lives in memory; once every one is inlined the local splits into plain locals,
// so the calls are weighed together (ManagedInliningRequest.ReceiverCalls).
internal static class ReceiverAddressedLocals
{
    public static ImmutableDictionary<int, LocalReceiverCalls> Of(
        CilMethodBody body,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        StackSlotProducers producers)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        ArgumentNullException.ThrowIfNull(producers);
        var instructions = body.Instructions;
        // The addresses taken of each local, less those a field access or initobj consumes in place.
        var addresses = new Dictionary<int, int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
            {
                addresses[local] = addresses.GetValueOrDefault(local) + 1;
            }
        }
        if (addresses.Count == 0)
        {
            return ImmutableDictionary<int, LocalReceiverCalls>.Empty;
        }
        for (var index = 0; index < instructions.Length; index++)
        {
            // The address is the top operand of ldfld and initobj, and the one below the value of stfld.
            var below = instructions[index].Operation switch
            {
                CilOperation.LoadField or CilOperation.InitializeObject => 1,
                CilOperation.StoreField => 2,
                _ => 0,
            };
            if (below > 0 && instructionEntryStacks.TryGetValue(instructions[index].Offset, out var entry) &&
                entry.Length >= below && producers.Find(index, entry.Length - below) is { } producer &&
                instructions[producer] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
            {
                addresses[local]--;
            }
        }
        var calls = new Dictionary<int, List<(CilInstruction Call, MethodInstanceModel Method)>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not
                {
                    Operation: CilOperation.Call or CilOperation.CallVirtual,
                    Operand: CilOperand.MethodInstance { Value: { Definition.IsStatic: false, DeclaringType.IsValueType: true } method },
                } ||
                index > 0 && instructions[index - 1].Operation == CilOperation.Constrained ||
                !instructionEntryStacks.TryGetValue(instructions[index].Offset, out var stack))
            {
                continue;
            }
            var receiver = stack.Length - method.Signature.ParameterTypes.Length - 1;
            if (receiver >= 0 && producers.Find(index, receiver) is { } producer &&
                instructions[producer] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
            {
                if (!calls.TryGetValue(local, out var received))
                {
                    calls[local] = received = [];
                }
                received.Add((instructions[index], method));
            }
        }
        var locals = ImmutableDictionary.CreateBuilder<int, LocalReceiverCalls>();
        foreach (var (local, received) in calls)
        {
            if (received.Count == addresses.GetValueOrDefault(local))
            {
                locals[local] = new([.. received]);
            }
        }
        return locals.ToImmutable();
    }

    // The local of the call's receiver, among the locals the body takes the address of only as receivers.
    public static LocalReceiverCalls? Receiving(
        ImmutableDictionary<int, LocalReceiverCalls> locals,
        CilMethodBody body,
        int callerIndex,
        StackSlotProducers producers,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks)
    {
        if (locals.IsEmpty || body.Instructions[callerIndex] is not
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value: { Definition.IsStatic: false, DeclaringType.IsValueType: true } method },
            } ||
            !instructionEntryStacks.TryGetValue(body.Instructions[callerIndex].Offset, out var stack))
        {
            return null;
        }
        var receiver = stack.Length - method.Signature.ParameterTypes.Length - 1;
        return receiver >= 0 && producers.Find(callerIndex, receiver) is { } producer &&
            body.Instructions[producer] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } &&
            locals.TryGetValue(local, out var calls)
            ? calls
            : null;
    }
}

// The calls whose receiver is one local's address, every address the body takes of it, with the methods they call.
// Whether inlining frees the local depends on all of them, so it is weighed once for the group.
internal sealed class LocalReceiverCalls(ImmutableArray<(CilInstruction Call, MethodInstanceModel Method)> calls)
{
    public ImmutableArray<(CilInstruction Call, MethodInstanceModel Method)> Calls { get; } = calls;

    // Whether every call's callee is one the resolver takes for the group, once weighed.
    public bool? Inlinable { get; set; }
}

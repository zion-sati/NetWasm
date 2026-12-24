// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;

internal sealed class ReceiverLocalReader : IReceiverLocalReader
{
    public int? Read(StackSlotProducers producers, int call)
    {
        ArgumentNullException.ThrowIfNull(producers);
        var instructions = producers.Body.Instructions;
        if (instructions[call] is not
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value: { Definition.IsStatic: false, DeclaringType.IsValueType: true } method },
            } ||
            !producers.Stacks.TryGetValue(instructions[call].Offset, out var stack))
        {
            return null;
        }
        var receiver = stack.Length - method.ArgumentCount;
        return receiver >= 0 && producers.Find(call, receiver) is { } producer &&
            instructions[producer] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }
            ? local
            : null;
    }
}

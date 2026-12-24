// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal sealed class AddressedLocalTracer : IAddressedLocalTracer
{
    public AddressedLocal? Trace(StackSlotProducers producers, int first, int consumer, int slot)
    {
        ArgumentNullException.ThrowIfNull(producers);
        var instructions = producers.Body.Instructions;
        var producer = producers.Find(consumer, slot);
        while (producer is { } index)
        {
            switch (instructions[index])
            {
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }:
                    return new(local, index);
                case { Operation: CilOperation.ConvertNativeUInt or CilOperation.ConvertNativeInt }:
                    producer = producers.FindTop(index);
                    continue;
                case { Operation: CilOperation.Add }:
                    producer = OffsetAddress(producers, index);
                    continue;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var temporary } }:
                    producer = StoreBefore(producers, first, index, temporary) is { } store ? producers.FindTop(store) : null;
                    continue;
                default:
                    return null;
            }
        }
        return null;
    }

    // The operand of an addition whose other operand is a constant.
    private static int? OffsetAddress(StackSlotProducers producers, int addition)
    {
        var depth = producers.Stacks[producers.Body.Instructions[addition].Offset].Length;
        return producers.Find(addition, depth - 2) is not { } left || producers.FindTop(addition) is not { } right ? null
            : IsConstant(producers, right) ? left
            : IsConstant(producers, left) ? right
            : null;
    }

    // A constant offset, behind numeric conversions.
    private static bool IsConstant(StackSlotProducers producers, int index)
    {
        var instructions = producers.Body.Instructions;
        while (instructions[index].Operation is
               CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.ConvertNumeric)
        {
            if (producers.FindTop(index) is not { } source) return false;
            index = source;
        }
        return instructions[index].Operation is CilOperation.LoadInt32 or CilOperation.LoadInt64;
    }

    private static int? StoreBefore(StackSlotProducers producers, int first, int load, int temporary)
    {
        for (var index = load - 1; index >= first; index--)
        {
            if (producers.Body.Instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var target } } &&
                target == temporary)
            {
                return index;
            }
        }
        return null;
    }
}

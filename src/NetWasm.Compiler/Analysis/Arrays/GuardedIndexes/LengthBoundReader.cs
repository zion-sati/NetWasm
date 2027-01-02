// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// The length is array.Length itself, or an int local that holds it (IArrayLengthLocalFinder). A length is not below zero, so
// less a constant that is not either it stays within int.
internal sealed class LengthBoundReader(IHeldSlotResolver held) : ILengthBoundReader
{
    private readonly IHeldSlotResolver _held = held ?? throw new ArgumentNullException(nameof(held));

    public LengthBound? Read(HeldSlots slots, IReadOnlyDictionary<int, ArrayLengthLocal> lengths, DominatorTree dominators, int? producer, int guard)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(lengths);
        ArgumentNullException.ThrowIfNull(dominators);
        var (length, lookahead) = (producer, 0);
        if (producer is { } subtraction && slots.Instructions[subtraction].Operation == CilOperation.Subtract &&
            slots.Producer(subtraction, 0) is { } taking &&
            slots.Instructions[taking] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 and var constant } })
        {
            (length, lookahead) = (slots.Producer(subtraction, 1), constant);
        }
        return Array(slots, lengths, dominators, length, guard) is { } array ? new(array, lookahead) : null;
    }

    private Slot? Array(HeldSlots slots, IReadOnlyDictionary<int, ArrayLengthLocal> lengths, DominatorTree dominators, int? producer, int guard)
    {
        if (producer is { } conversion && slots.Instructions[conversion].Operation == CilOperation.ConvertInt32)
        {
            return slots.Producer(conversion, 0) is { } read && slots.Instructions[read].Operation == CilOperation.LoadArrayLength
                ? _held.Resolve(slots, slots.Producer(read, 0), guard)
                : null;
        }
        // The guard ends its block, so a read in the same one comes before it.
        return _held.Resolve(slots, producer, guard) is { IsArgument: false } local && lengths.TryGetValue(local.Index, out var length) &&
            dominators[slots.Blocks[guard]].Contains(slots.Blocks[length.LengthRead])
                ? length.Array
                : null;
    }
}

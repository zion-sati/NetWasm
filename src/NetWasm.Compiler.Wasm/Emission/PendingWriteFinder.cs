// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

internal interface IPendingWriteFinder
{
    // The positions of the values waiting on the stack (each the load that read it, of a local, an argument or memory, or
    // null, which waits for nothing) that a write may change. The target is the stloc or starg that writes, or the ldloca
    // or ldarga that pushed the address written through. A null target is an address of no slot known, or a call's writes.
    ImmutableArray<int> Find(EscapingSlots escaping, CilInstruction? target, IReadOnlyList<CilInstruction?> waiting);
}

// A store to a local or argument, or through its own address, writes only that slot, which a value read through a
// reference (a field's or an object's) may lie in once an address of the slot escapes. Any other address came from a slot
// whose address escapes, from memory, or from an earlier block, so it may write an escaping slot or anything in memory; a
// value pushed in this block above an earlier block's address is taken by the store before the write.
internal sealed class PendingWriteFinder : IPendingWriteFinder
{
    public ImmutableArray<int> Find(EscapingSlots escaping, CilInstruction? target, IReadOnlyList<CilInstruction?> waiting)
    {
        ArgumentNullException.ThrowIfNull(escaping);
        ArgumentNullException.ThrowIfNull(waiting);
        var changed = ImmutableArray.CreateBuilder<int>();
        for (var position = 0; position < waiting.Count; position++)
        {
            if (waiting[position] is { } value && MayChange(escaping, target, value))
            {
                changed.Add(position);
            }
        }
        return changed.ToImmutable();
    }

    private static bool MayChange(EscapingSlots escaping, CilInstruction? target, CilInstruction value) => value.Operation switch
    {
        CilOperation.LoadLocal => target is null
            ? escaping.Contains(value)
            : target.Operation is CilOperation.StoreLocal or CilOperation.LoadLocalAddress && NamesTheSlotOf(target, value),
        CilOperation.LoadArgument => target is null
            ? escaping.Contains(value)
            : target.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress && NamesTheSlotOf(target, value),
        CilOperation.LoadArrayElement or CilOperation.LoadStaticField => target is null,
        CilOperation.LoadField or CilOperation.LoadObject => target is null || escaping.Contains(target),
        _ => false,
    };

    private static bool NamesTheSlotOf(CilInstruction target, CilInstruction value) =>
        CilOperandReader.GetIndex(target) == CilOperandReader.GetIndex(value);
}

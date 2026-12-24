// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

internal interface IPendingWriteFinder
{
    // The positions of the values waiting on the stack (each the load that read it: a local's, an argument's or an array
    // element's; an address of a local or argument, or null, waits for nothing) that a write through the address
    // `target` pushed may change. A null target is an address the stack walk cannot name, or a call's writes.
    ImmutableArray<int> Find(EscapingSlots escaping, CilInstruction? target, IReadOnlyList<CilInstruction?> waiting);
}

// A local's or argument's own address writes only that slot. Any other address came from a slot whose address escapes,
// from memory, or from an earlier block, so it may write an escaping slot or any array element; a value pushed in this
// block above an earlier block's address is taken by the store before the write.
internal sealed class PendingWriteFinder : IPendingWriteFinder
{
    public ImmutableArray<int> Find(EscapingSlots escaping, CilInstruction? target, IReadOnlyList<CilInstruction?> waiting)
    {
        ArgumentNullException.ThrowIfNull(escaping);
        ArgumentNullException.ThrowIfNull(waiting);
        var changed = ImmutableArray.CreateBuilder<int>();
        for (var position = 0; position < waiting.Count; position++)
        {
            if (waiting[position] is { } value &&
                value.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadArrayElement &&
                MayChange(escaping, target, value))
            {
                changed.Add(position);
            }
        }
        return changed.ToImmutable();
    }

    private static bool MayChange(EscapingSlots escaping, CilInstruction? target, CilInstruction value) => target switch
    {
        { Operation: CilOperation.LoadLocalAddress } local => value.Operation == CilOperation.LoadLocal &&
            CilOperandReader.GetIndex(value) == CilOperandReader.GetIndex(local),
        { Operation: CilOperation.LoadArgumentAddress } argument => value.Operation == CilOperation.LoadArgument &&
            CilOperandReader.GetIndex(value) == CilOperandReader.GetIndex(argument),
        _ => value.Operation == CilOperation.LoadArrayElement || escaping.Contains(value),
    };
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// `while (k <= last[i])`, where the loop doesn't change i: without a snapshot, every turn reads the array's length and computes
// the element's address again. Where the index changes, the address does too, and a snapshot would only hold two more values
// in registers.
internal sealed class LoopArrayReadFinder : ILoopArrayReadFinder
{
    public IReadOnlySet<ArrayReferenceSlot> Find(
        IReadOnlyList<CilInstruction> loop, IReadOnlyDictionary<int, ArrayReferenceSlot> accesses, IReadOnlySet<ArrayReferenceSlot> grids)
    {
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(accesses);
        ArgumentNullException.ThrowIfNull(grids);
        var stored = loop.Where(static at => at.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
            .Select(static at => new ArrayReferenceSlot(at.Operation == CilOperation.StoreArgument, CilOperandReader.GetIndex(at)))
            .ToHashSet();
        var found = new HashSet<ArrayReferenceSlot>();
        for (var index = 0; index < loop.Count; index++)
        {
            if (accesses.TryGetValue(loop[index].Offset, out var array) &&
                (grids.Contains(array) ||
                 loop[index].Operation is CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference
                     or CilOperation.LoadArrayElementAddress &&
                 index > 0 && Stays(loop[index - 1], stored)))
            {
                found.Add(array);
            }
        }
        return found;
    }

    // Whether the instruction pushes the same value on every turn.
    private static bool Stays(CilInstruction push, HashSet<ArrayReferenceSlot> stored) =>
        push.Operation == CilOperation.LoadInt32 ||
        push.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument &&
        !stored.Contains(new(push.Operation == CilOperation.LoadArgument, CilOperandReader.GetIndex(push)));
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// `length = array.Length` as the local's only store, in the block that reads the length, with every store to the array on the
// way to it (each strictly dominates the instruction that reads it). Whatever that block dominates finds the two still
// matching: a path from a store to the array that did not read the length again would be a path to there that never read
// it. A length read in one block and stored in another could be read again and not stored.
//
// Where a method has handlers, control reaches one from the middle of a block, which dominance between blocks does not
// say, so none is found.
internal sealed class ArrayLengthLocalFinder(IHeldSlotResolver held) : IArrayLengthLocalFinder
{
    private readonly IHeldSlotResolver _held = held ?? throw new ArgumentNullException(nameof(held));
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    public IReadOnlyDictionary<int, ArrayLengthLocal> Find(
        ValidatedControlFlowGraph controlFlow, HeldSlots slots, DominatorTree dominators)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(dominators);
        var found = new Dictionary<int, ArrayLengthLocal>();
        var body = controlFlow.Graph.MethodBody;
        if (!body.ExceptionRegions.IsEmpty) return found;
        foreach (var (local, stores) in slots.Stores)
        {
            // A narrower local would keep only the length's low bits.
            if (local.IsArgument || stores.Length != 1 || slots.Exposed.Contains(local) ||
                body.LocalSignatureTypes[local.Index] != Int32 ||
                slots.Producer(stores[0], 0) is not { } conversion ||
                slots.Instructions[conversion].Operation != CilOperation.ConvertInt32 ||
                slots.Producer(conversion, 0) is not { } read ||
                slots.Instructions[read].Operation != CilOperation.LoadArrayLength ||
                slots.Blocks[read] != slots.Blocks[stores[0]] ||
                _held.Resolve(slots, slots.Producer(read, 0), read) is not { } array)
            {
                continue;
            }
            if (slots.Stores.TryGetValue(array, out var arrays) && !arrays.All(store => slots.Blocks[store] == slots.Blocks[read]
                    ? store < read
                    : dominators[slots.Blocks[read]].Contains(slots.Blocks[store])))
            {
                continue;
            }
            found.Add(local.Index, new(array, read));
        }
        return found;
    }
}

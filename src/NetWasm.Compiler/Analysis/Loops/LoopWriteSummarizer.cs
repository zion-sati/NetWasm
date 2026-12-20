// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

// A local's or argument's stores in a loop: how many, and the last one's instruction and block.
internal readonly record struct SlotStores(int Count, int Last, int Block);

// What a loop does to the method's locals and arguments: the ones it stores, and the ones whose address it takes.
internal sealed record LoopWrites(IReadOnlyDictionary<Slot, SlotStores> Stores, IReadOnlySet<Slot> Addressed);

internal interface ILoopWriteSummarizer
{
    LoopWrites Summarize(LoopMethod method, NaturalLoop loop);
}

// The loop's stores to locals and arguments, and the ones whose address it takes, from one walk of its instructions.
internal sealed class LoopWriteSummarizer(ISlotAccessReader slots) : ILoopWriteSummarizer
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public LoopWrites Summarize(LoopMethod method, NaturalLoop loop)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(loop);
        var stores = new Dictionary<Slot, SlotStores>();
        var addressed = new HashSet<Slot>();
        foreach (var block in loop.Blocks)
        {
            foreach (var index in method.Indices(block))
            {
                switch (_slots.Read(method.Body.Instructions[index]))
                {
                    case { Kind: SlotAccessKind.Store, Slot: var slot }:
                        stores[slot] = new(stores.GetValueOrDefault(slot).Count + 1, index, block);
                        break;
                    case { Kind: SlotAccessKind.Address, Slot: var slot }:
                        addressed.Add(slot);
                        break;
                }
            }
        }
        return new(stores, addressed);
    }
}

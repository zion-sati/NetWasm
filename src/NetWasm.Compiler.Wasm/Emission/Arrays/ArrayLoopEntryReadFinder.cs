// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// `var items = _items; for (var i = 0; i < items.Length; i++)`: the code that stores the array runs on into the loop, whose
// entry checks it for null, so the entry can read its length and data address as well.
internal sealed class ArrayLoopEntryReadFinder : IArrayLoopEntryReadFinder
{
    public ArrayLoopEntryReads Find(
        StructuredMethod method,
        ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> checks,
        ImmutableHashSet<ArrayReferenceSlot> slots,
        ImmutableDictionary<int, ArrayReferenceSlot> accesses)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(checks);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(accesses);
        if (checks.IsEmpty) return ArrayLoopEntryReads.None;
        var walk = new CodeAheadOfLoops();
        walk.Walk(new([method.Body]), true);
        var stores = ImmutableHashSet.CreateBuilder<int>();
        var loops = ImmutableDictionary.CreateBuilder<StructuredBlockId, ImmutableHashSet<ArrayReferenceSlot>>();
        foreach (var (code, condition) in walk.Found)
        {
            if (walk.Occurrences[code] != 1 || !checks.TryGetValue(condition, out var arrays)) continue;
            var left = LastStores(method.Blocks[code].Instructions, accesses).Where(pair => slots.Contains(pair.Key) && arrays.Contains(pair.Key)).ToArray();
            if (left.Length == 0) continue;
            stores.UnionWith(left.Select(static pair => pair.Value));
            loops[condition] = [.. left.Select(static pair => pair.Key)];
        }
        return new(stores.ToImmutable(), loops.ToImmutable());
    }

    // The slots a block's end leaves stored and not accessed since, with the store's offset.
    private static Dictionary<ArrayReferenceSlot, int> LastStores(
        ImmutableArray<CilInstruction> instructions, ImmutableDictionary<int, ArrayReferenceSlot> accesses)
    {
        var stored = new Dictionary<ArrayReferenceSlot, int>();
        foreach (var instruction in instructions)
        {
            if (instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
            {
                stored[new(instruction.Operation == CilOperation.StoreArgument, CilOperandReader.GetIndex(instruction))] = instruction.Offset;
            }
            else if (accesses.TryGetValue(instruction.Offset, out var accessed))
            {
                stored.Remove(accessed);
            }
        }
        return stored;
    }

    // Each loop with a condition ahead of its body that code in the same sequence comes right before, and how often each block
    // occurs: a block with a copy elsewhere may also run without the loop after it.
    private sealed class CodeAheadOfLoops : StructuredOccurrenceWalker<bool>
    {
        public List<(StructuredBlockId Code, StructuredBlockId Condition)> Found { get; } = [];

        public Dictionary<StructuredBlockId, int> Occurrences { get; } = [];

        // The method's body is a region too, so that Enter meets every sequence.
        protected override bool Descends(StructuredRegion region) => region is StructuredSequence || base.Descends(region);

        protected override void Enter(StructuredRegion region, bool context)
        {
            for (var index = 0; index < BodyCountOf(region); index++) Pairs(BodyOf(region, index));
            base.Enter(region, context);
        }

        protected override void VisitOccurrence(StructuredBlockOccurrence occurrence, bool context) =>
            Occurrences[occurrence.Block] = Occurrences.GetValueOrDefault(occurrence.Block) + 1;

        private void Pairs(StructuredSequence sequence)
        {
            for (var index = 1; index < sequence.Regions.Length; index++)
            {
                if (sequence.Regions[index - 1] is StructuredCode code && sequence.Regions[index] is StructuredLoop { Condition: { } condition })
                {
                    Found.Add((code.Occurrence.Block, condition.Block));
                }
            }
        }
    }
}

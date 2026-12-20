// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An element access of a one-dimensional array, held in a slot or a row x[i]: within a block, an access repeats an
// earlier one while neither its array nor its index slot has been stored, so it skips both checks; one whose array
// an earlier access checked skips its null check. A stable slot's access may be proven across blocks.
internal sealed class ElementAccessRecorder : IArrayAccessRecorder
{
    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadArrayElement, CilOperation.LoadArrayElementReference, CilOperation.LoadArrayElementAddress,
        CilOperation.StoreArrayElement, CilOperation.StoreArrayElementReference,
    ];

    public void Record(ArrayAccessSite site, ArrayAccessFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var (block, instruction, stack, origins) = site;
        // The array beneath the index, and the value for a store.
        var consumed = instruction.Operation is CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference ? 3 : 2;
        // A slot exposed by address can change without a store instruction.
        if (origins[^consumed].Slot is { } array && !facts.Exposed.Contains(array) &&
            origins[^(consumed - 1)] is var index && !(index.Slot is { } indexSlot && facts.Exposed.Contains(indexSlot)) &&
            stack[stack.Length - consumed + 1] == CliValueKind.I4)
        {
            var stablePair = index.Known && facts.Stable.Contains(array) &&
                (index.Slot is null || facts.Stable.Contains(index.Slot.Value));
            if (index.Known && facts.CheckedPairs.Contains((array, index)))
            {
                facts.CheckedAccesses.Add(instruction.Offset);
            }
            else
            {
                facts.Dereference(array, instruction.Offset, block);
                if (stablePair) facts.UnprovenPairs.Add((block, instruction.Offset, array, index));
            }
            if (stablePair)
            {
                if (!facts.PairBlocks.TryGetValue((array, index), out var blocks)) facts.PairBlocks[(array, index)] = blocks = [];
                blocks.Add(block);
            }
            facts.CheckedReferences.Add(array);
            if (index.Known) facts.CheckedPairs.Add((array, index));
        }
        else if (origins[^consumed].Of is { } row && !row.Exposed(facts.Exposed) &&
            origins[^(consumed - 1)] is var rowIndex && !(rowIndex.Slot is { } rowIndexSlot && facts.Exposed.Contains(rowIndexSlot)) &&
            stack[stack.Length - consumed + 1] == CliValueKind.I4)
        {
            if (rowIndex.Known && facts.CheckedRowPairs.Contains((row, rowIndex)))
            {
                facts.CheckedAccesses.Add(instruction.Offset);
            }
            else if (facts.CheckedRows.Contains(row))
            {
                facts.NonNull.Add(instruction.Offset);
            }
            facts.CheckedRows.Add(row);
            if (rowIndex.Known) facts.CheckedRowPairs.Add((row, rowIndex));
        }
    }
}

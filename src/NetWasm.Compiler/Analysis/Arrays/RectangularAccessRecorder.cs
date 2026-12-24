// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An element access of a rectangular array held in a slot: the dimensions share their bounds between accesses, so
// within a block an access skips the check of each dimension whose index an earlier access to the same array checked
// against it, as `a[j, k] = a[i, k] + a[j, k]` checks k once and j once.
internal sealed class RectangularAccessRecorder(IRectangularRankFinder ranks) : IArrayAccessRecorder
{
    private readonly IRectangularRankFinder _ranks = ranks ?? throw new ArgumentNullException(nameof(ranks));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadRectangularArrayElement, CilOperation.StoreRectangularArrayElement,
        CilOperation.LoadRectangularArrayElementAddress,
    ];

    public void Record(ArrayAccessSite site, ArrayAccessFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var (block, instruction, stack, origins) = site;
        // The array beneath one index for each dimension, and the value for a store.
        if (_ranks.Find(instruction) is { } rank &&
            (instruction.Operation == CilOperation.StoreRectangularArrayElement ? rank + 2 : rank + 1) is var taken &&
            stack.Length >= taken && origins[^taken].Slot is { } rectangular && !facts.Exposed.Contains(rectangular))
        {
            var first = stack.Length - taken + 1;
            var usable = new List<(int Dimension, ArrayAccessOrigin Index)>();
            for (var dimension = 0; dimension < rank; dimension++)
            {
                var position = origins[first + dimension];
                if (!position.Known || position.Slot is { } positionSlot && facts.Exposed.Contains(positionSlot))
                {
                    continue;
                }
                if (facts.CheckedDimensions.Contains((rectangular, dimension, position))) facts.Dimensions.Add((instruction.Offset, dimension));
                usable.Add((dimension, position));
            }
            facts.Dereference(rectangular, instruction.Offset, block);
            facts.CheckedReferences.Add(rectangular);
            foreach (var (dimension, position) in usable) facts.CheckedDimensions.Add((rectangular, dimension, position));
        }
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class ArrayIndexBoundProjector(IStoredSlotReader stores) : IArrayIndexBoundProjector
{
    private readonly IStoredSlotReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Project(
        IReadOnlyList<BasicBlock> reached,
        IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> entries,
        IReadOnlySet<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(reached);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(offsets);
        var bounds = new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();
        foreach (var block in reached)
        {
            var holding = entries.GetValueOrDefault(block.Index) ?? [];
            foreach (var instruction in block.Instructions)
            {
                if (offsets.Contains(instruction.Offset)) bounds[instruction.Offset] = holding;
                if (_stores.Read(instruction) is { } slot && !holding.IsEmpty)
                {
                    holding = holding.Except(holding.Where(bound => bound.Array == slot || bound.Index == slot));
                }
            }
        }
        return bounds;
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// A branch goes to its target, and any instruction of a protected block to the block's handler or filter.
internal sealed class EarliestReturnFinder : IEarliestReturnFinder
{
    public int[] Find(MethodBranchLayout layout, ImmutableArray<CilExceptionRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var count = layout.Instructions.Length;
        var targets = new int[count];
        for (var index = 0; index < count; index++) targets[index] = layout.Targets[index] < 0 ? int.MaxValue : layout.Targets[index];
        foreach (var region in regions)
        {
            // The block's last instruction speaks for the others: what comes before it is before its successor too.
            var end = region.TryOffset + region.TryLength;
            var last = (end > layout.Instructions[^1].Offset ? count : layout.Indices[end]) - 1;
            targets[last] = Math.Min(targets[last], layout.Indices[region.FilterOffset ?? region.HandlerOffset]);
        }
        var earliest = new int[count];
        var lowest = int.MaxValue;
        for (var index = count - 1; index >= 0; index--)
        {
            earliest[index] = lowest;
            lowest = Math.Min(lowest, targets[index]);
        }
        return earliest;
    }
}

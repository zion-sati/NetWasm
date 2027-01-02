// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// `older.Value = new Box(3).Value` loads the older object, makes the newer one and then writes to the older. The write
// belongs to the older object, and the field locals are the newer one's by then. A use stays within its block, so what
// comes between its load and its end lies between them in the body.
internal sealed class ObjectUseInterruptionDetector : IObjectUseInterruptionDetector
{
    public bool Detect(ImmutableArray<ReplaceableAllocation> allocations, IEnumerable<ObjectUse> uses)
    {
        ArgumentNullException.ThrowIfNull(uses);
        // In the body's order, as they are found.
        var made = allocations.Select(static allocation => allocation.Index).ToImmutableArray();
        return uses.Any(use =>
        {
            // The use's load is no allocation, so the search gives the place of the first one after it.
            var next = ~made.BinarySearch(use.Load);
            return next < made.Length && made[next] < use.End;
        });
    }
}

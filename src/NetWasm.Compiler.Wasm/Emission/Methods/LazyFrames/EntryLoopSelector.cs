// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

// A safepoint on a loop's cycle that publishes would test the frame on every pass and enter it on one of them,
// and the frame stays entered for the rest: the loop enters it before it begins instead, so its passes neither test
// it nor enter it, and a path that never reaches the loop still never enters it. The outermost such loop only (the
// loops inside it run entered), and only a loop none of whose blocks also occurs outside it, so that the entry
// before it runs before any of them.
internal sealed class EntryLoopSelector : IEntryLoopSelector
{
    public List<StructuredLoopRegion> Select(StructuredMethod method, HashSet<int> publishingOffsets)
    {
        var cyclic = StructuredCycles.Blocks(method);
        var chosen = new List<StructuredLoopRegion>();
        var regions = new HashSet<StructuredRegion>(ReferenceEqualityComparer.Instance);
        foreach (var loop in StructuredLoopRegions.Collect(method))
        {
            if (!loop.Exclusive || loop.Enclosing.Any(regions.Contains)) continue;
            if (!loop.Blocks.Any(block => cyclic.Contains(block) && StructuredBlockEdges.Offsets(method.Blocks[block]).Any(publishingOffsets.Contains)))
            {
                continue;
            }
            chosen.Add(loop);
            regions.Add(loop.Region);
        }
        return chosen;
    }
}

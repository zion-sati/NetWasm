// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A protected block that holds the whole loop and starts with it is not one the loop enters: its catches leave that block,
// not the loop.
internal sealed class EnteredProtectedBlockFinder : IEnteredProtectedBlockFinder
{
    public IReadOnlyList<CilExceptionRegion> Find(ControlFlowGraph graph, ImmutableHashSet<int> loop)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(loop);
        var started = loop.SelectMany(graph.RegionBlocks.TryRegionsStartingAt).ToArray();
        if (started.Length == 0) return [];
        var last = loop.Max(block => graph.GetBlock(block).StartOffset);
        return [.. started.Where(region => last >= region.TryOffset + region.TryLength)];
    }
}

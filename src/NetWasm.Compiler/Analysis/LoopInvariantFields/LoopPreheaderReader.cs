// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

internal sealed class LoopPreheaderReader : ILoopPreheaderReader
{
    public BasicBlock? Read(ControlFlowGraph graph, ImmutableHashSet<int> loop)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(loop);
        // The method's caller enters a loop that holds its first block, so no block runs before every entry to it.
        if (loop.Contains(graph.Entry.Index)) return null;
        var headers = loop
            .Where(block => graph.Predecessors[block].Any(predecessor => !loop.Contains(predecessor)))
            .ToArray();
        if (headers is not [var header])
        {
            return null;
        }

        var entries = graph.Predecessors[header].Where(predecessor => !loop.Contains(predecessor)).ToArray();
        if (entries is not [var entry] || graph.Successors[entry].Length != 1)
        {
            return null;
        }

        // The block's one successor is the header, so its jump goes there.
        var preheader = graph.GetBlock(entry);
        return preheader.Terminator.Operation == CilOperation.Branch ? preheader : null;
    }
}

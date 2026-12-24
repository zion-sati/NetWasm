// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

// The blocks from which a block that may publish is reachable, along normal successors and from a protected block
// to its groups' handlers: one backward pass from the blocks that may publish, instead of a search forward from
// each group's handlers, which follows every handler around each block it meets. A block reaches its predecessors;
// a group's handler entry, once reached, reaches every protected block of the group, each group's once.
internal sealed class PublicationReachReader : IPublicationReachReader
{
    public HashSet<StructuredBlockId> Read(
        StructuredMethod method,
        Dictionary<StructuredBlockId, List<StructuredBlockId>> predecessors,
        HashSet<StructuredBlockId> mayPublish)
    {
        var groupsEnteredAt = new Dictionary<StructuredBlockId, List<StructuredExceptionGroupId>>();
        foreach (var (id, groupEntries) in StructuredBlockEdges.HandlerEntries(method))
        {
            foreach (var entry in groupEntries)
            {
                if (!groupsEnteredAt.TryGetValue(entry, out var groups)) groupsEnteredAt[entry] = groups = [];
                groups.Add(id);
            }
        }
        var reaching = new HashSet<StructuredBlockId>(mayPublish);
        var pending = new Queue<StructuredBlockId>(mayPublish);
        var groupsTaken = new HashSet<StructuredExceptionGroupId>();
        while (pending.TryDequeue(out var block))
        {
            foreach (var predecessor in predecessors[block])
            {
                if (reaching.Add(predecessor)) pending.Enqueue(predecessor);
            }
            if (!groupsEnteredAt.TryGetValue(block, out var groups)) continue;
            foreach (var id in groups)
            {
                if (!groupsTaken.Add(id)) continue;
                foreach (var protectedBlock in method.ExceptionGroups[id].ProtectedBlocks)
                {
                    if (reaching.Add(protectedBlock)) pending.Enqueue(protectedBlock);
                }
            }
        }
        return reaching;
    }
}

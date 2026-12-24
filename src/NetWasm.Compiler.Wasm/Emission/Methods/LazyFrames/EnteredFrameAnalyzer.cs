// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

// Where every path has entered the frame: a forward analysis over blocks, entered at a block's end when entered at
// its start or when it publishes, and at its start when entered at the end of every predecessor. A method's entry
// has no frame; a handler's entry has one only when its block is eager (its pad restores the local the block saved
// after entering the frame), whatever the throw point held. An entry loop's blocks have one throughout, whatever
// their predecessors outside it held, since the loop entered it before it began. A tail copy shares its offsets with
// the original, so an offset is entered only when it is in every copy. Also the blocks entered at their end.
internal sealed class EnteredFrameAnalyzer : IEnteredFrameAnalyzer
{
    public EnteredFrame Analyze(
        StructuredMethod method,
        PublicationSites sites,
        ImmutableHashSet<StructuredExceptionGroupId> eager,
        HashSet<StructuredBlockId> loopBlocks)
    {
        var (publishing, publishingOffsets, _) = sites;
        var fixedStart = new Dictionary<StructuredBlockId, bool> { [method.EntryBlock] = false };
        foreach (var (id, groupEntries) in StructuredBlockEdges.HandlerEntries(method))
        {
            foreach (var entry in groupEntries)
            {
                fixedStart[entry] = (!fixedStart.TryGetValue(entry, out var known) || known) && eager.Contains(id);
            }
        }
        foreach (var block in loopBlocks) fixedStart[block] = true;
        // Optimistic start, lowered until stable: a block no path reaches keeps true, which nothing executes.
        var atStart = method.Blocks.Keys.ToDictionary(static id => id, id => fixedStart.GetValueOrDefault(id, true));
        var pending = new Queue<StructuredBlockId>(method.Blocks.Keys.OrderBy(static id => id.Value));
        var queued = new HashSet<StructuredBlockId>(pending);
        while (pending.TryDequeue(out var block))
        {
            queued.Remove(block);
            var atEnd = atStart[block] || publishing.Contains(block);
            foreach (var next in method.Blocks[block].Exit.GetSuccessors())
            {
                if (!atStart[next] || atEnd || loopBlocks.Contains(next)) continue;
                atStart[next] = false;
                if (queued.Add(next)) pending.Enqueue(next);
            }
        }

        var offsets = new Dictionary<int, bool>();
        foreach (var (id, block) in method.Blocks)
        {
            var entered = atStart[id];
            foreach (var offset in StructuredBlockEdges.Offsets(block))
            {
                offsets[offset] = (!offsets.TryGetValue(offset, out var known) || known) && entered;
                if (publishingOffsets.Contains(offset)) entered = true;
            }
        }
        return new(offsets.Where(static pair => pair.Value).Select(static pair => pair.Key).ToImmutableHashSet(),
            [.. method.Blocks.Keys.Where(id => atStart[id] || publishing.Contains(id))]);
    }
}

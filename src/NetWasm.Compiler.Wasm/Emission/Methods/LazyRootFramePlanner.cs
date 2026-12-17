// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// A method that enters its root frame lazily: its frame local is 0 until the first safepoint that publishes a root,
// which enters (and zeroes) the frame there. EagerGroups are the protected blocks that enter it before they begin,
// since one of their handlers, or the code a handler flows into, reaches a safepoint that publishes: a landing pad
// rewinds the arenas to the block's marks, which would pop a frame entered inside the block, slots and all. Entered
// holds the instruction offsets where every path has already entered the frame, which need neither its entry nor a
// test of it. EntryLoops are the loop regions (by reference) that enter the frame before they begin, since a safepoint
// on their cycle publishes.
internal sealed record LazyRootFramePlan(
    ImmutableHashSet<StructuredExceptionGroupId> EagerGroups,
    ImmutableHashSet<int> Entered)
{
    public ImmutableHashSet<StructuredRegion> EntryLoops { get; init; } =
        ImmutableHashSet.Create<StructuredRegion>(ReferenceEqualityComparer.Instance);
}

internal interface ILazyRootFramePlanner
{
    // Null when the method enters its root frame on entry.
    LazyRootFramePlan? Plan(StructuredMethod method, MethodEmissionContext context);
}

// A frame entered on entry costs every call its entry, zeroing and leave even where the path taken never publishes a
// root (an async method's direct call that completes, whose frame only its suspension, resumption and fault paths use).
// Lazy entry costs a test where a root is live at a safepoint, so the method takes it only when some path from entry to a
// return has none. An authoritative slot (written where its variable is stored) is written only in an entered frame,
// whose entry copies every authoritative variable in. The method keeps entry for a filter environment (whose funclets
// publish into the parent's frame) and a frame placed in a branch arm.
internal sealed class LazyRootFramePlanner(IRootClearElisionPlanner clears, IFallbackPublicationClassifier fallbacks) :
    ILazyRootFramePlanner
{
    private readonly IRootClearElisionPlanner _clears = clears ?? throw new ArgumentNullException(nameof(clears));
    private readonly IFallbackPublicationClassifier _fallbacks = fallbacks ?? throw new ArgumentNullException(nameof(fallbacks));

    public LazyRootFramePlan? Plan(StructuredMethod method, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(context);
        if (context.RootSlotCount == 0 || !context.FilterEnvironment.IsEmpty ||
            context.TerminalBranchValueFramePlacement is not null || context.IsFilterFunclet || method.Blocks.IsEmpty)
        {
            return null;
        }

        // The blocks of each instruction offset, the exit's (a throw, a branch, a leave, a condition) among them: a block
        // copied where a tail is duplicated shares its offsets with the original.
        var blocksOf = new Dictionary<int, List<StructuredBlockId>>();
        foreach (var (id, block) in method.Blocks)
        {
            foreach (var offset in block.Instructions.Select(static instruction => instruction.Offset).Concat(StructuredBlockEdges.ExitOffset(block.Exit)))
            {
                if (!blocksOf.TryGetValue(offset, out var list)) blocksOf[offset] = list = [];
                list.Add(id);
            }
        }
        // A lazy frame starts zeroed, so its clear elisions, and the roots a throw-only point leaves unpublished where
        // their slot holds null, are those of a zeroed frame: such a point publishes nothing.
        var zeroed = _clears.Plan(method, context with { RootFrameStartsZeroed = true });
        // The blocks and offsets whose safepoint enters the frame on every path through it, and the blocks whose
        // safepoint may enter it. A publication on an allocation's fallback enters the frame itself; the path through
        // the allocation does not: it may enter the frame but need not.
        var publishing = new HashSet<StructuredBlockId>();
        var publishingOffsets = new HashSet<int>();
        var mayPublish = new HashSet<StructuredBlockId>();
        var fallbacks = _fallbacks.Classify(method, context);
        foreach (var (offset, point) in context.RootMap.Safepoints)
        {
            zeroed.TryGetValue((offset, false), out var knownZero);
            var deferred = DeferredRoots.Of(context.RootMap, point, knownZero);
            if (point.Roots.All(deferred.Contains) && point.ConstructorCallRoots.IsEmpty) continue;
            if (!blocksOf.TryGetValue(offset, out var ids)) return null;
            mayPublish.UnionWith(ids);
            if (fallbacks.Contains(offset)) continue;
            publishing.UnionWith(ids);
            publishingOffsets.Add(offset);
        }

        // Each group's handler entries.
        var entries = new Dictionary<StructuredExceptionGroupId, List<StructuredBlockId>>();
        foreach (var (id, group) in method.ExceptionGroups)
        {
            entries[id] = [.. group.Clauses.Select(static clause => clause.HandlerBlock)];
        }

        // Some path from entry to a return publishes nothing.
        if (!Reaches(method, [method.EntryBlock], publishing, block =>
                method.Blocks[block].Exit is StructuredTerminalExit { Instruction.Operation: CilOperation.Return }))
        {
            return null;
        }

        // A handler path that may enter the frame, an allocation's fallback included, needs it entered before the block.
        var predecessors = Predecessors(method);
        var reaching = MayReachPublication(method, predecessors, entries, mayPublish);
        var eagerGroups = entries
            .Where(pair => pair.Value.Any(reaching.Contains))
            .Select(static pair => pair.Key)
            .ToImmutableHashSet();
        var entryLoops = EntryLoops(method, publishingOffsets);
        var (entered, enteredAtEnd) = Entered(method, publishing, publishingOffsets, entries, eagerGroups,
            [.. entryLoops.SelectMany(static loop => loop.Blocks)]);
        // A loop every path already reaches entered needs no entry of its own; dropping it changes no block's state, since
        // each of its blocks still has every predecessor entered at its end.
        return new(eagerGroups, entered)
        {
            EntryLoops = ImmutableHashSet.CreateRange<StructuredRegion>(ReferenceEqualityComparer.Instance, entryLoops
                .Where(loop => !loop.Blocks.All(block => predecessors[block]
                    .All(predecessor => loop.Blocks.Contains(predecessor) || enteredAtEnd.Contains(predecessor))))
                .Select(static loop => loop.Region)),
        };
    }

    // The blocks from which a block that may publish is reachable, along normal successors and from a protected block
    // to its groups' handlers: one backward pass from the blocks that may publish, instead of a search forward from
    // each group's handlers, which follows every handler around each block it meets. A block reaches its predecessors;
    // a group's handler entry, once reached, reaches every protected block of the group, each group's once.
    private static HashSet<StructuredBlockId> MayReachPublication(
        StructuredMethod method,
        Dictionary<StructuredBlockId, List<StructuredBlockId>> predecessors,
        Dictionary<StructuredExceptionGroupId, List<StructuredBlockId>> entries,
        HashSet<StructuredBlockId> mayPublish)
    {
        var groupsEnteredAt = new Dictionary<StructuredBlockId, List<StructuredExceptionGroupId>>();
        foreach (var (id, groupEntries) in entries)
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

    // A safepoint on a loop's cycle that publishes would test the frame on every pass and enter it on one of them,
    // and the frame stays entered for the rest: the loop enters it before it begins instead, so its passes neither test
    // it nor enter it, and a path that never reaches the loop still never enters it. The outermost such loop only (the
    // loops inside it run entered), and only a loop none of whose blocks also occurs outside it, so that the entry
    // before it runs before any of them.
    private static List<StructuredLoopRegion> EntryLoops(StructuredMethod method, HashSet<int> publishingOffsets)
    {
        var cyclic = StructuredCycles.Blocks(method);
        var chosen = new List<StructuredLoopRegion>();
        var regions = new HashSet<StructuredRegion>(ReferenceEqualityComparer.Instance);
        foreach (var loop in StructuredLoopRegions.Collect(method))
        {
            if (!loop.Exclusive || loop.Enclosing.Any(regions.Contains)) continue;
            if (!loop.Blocks.Any(block => cyclic.Contains(block) && Offsets(method.Blocks[block]).Any(publishingOffsets.Contains)))
            {
                continue;
            }
            chosen.Add(loop);
            regions.Add(loop.Region);
        }
        return chosen;
    }

    private static Dictionary<StructuredBlockId, List<StructuredBlockId>> Predecessors(StructuredMethod method)
    {
        var predecessors = method.Blocks.Keys.ToDictionary(static id => id, static _ => new List<StructuredBlockId>());
        foreach (var (id, block) in method.Blocks)
        {
            foreach (var next in StructuredBlockEdges.Successors(block.Exit))
            {
                predecessors[next].Add(id);
            }
        }
        return predecessors;
    }

    private static IEnumerable<int> Offsets(StructuredBlockDefinition block) =>
        block.Instructions.Select(static instruction => instruction.Offset).Concat(StructuredBlockEdges.ExitOffset(block.Exit));

    // Where every path has entered the frame: a forward analysis over blocks, entered at a block's end when entered at
    // its start or when it publishes, and at its start when entered at the end of every predecessor. A method's entry
    // has no frame; a handler's entry has one only when its block is eager (its pad restores the local the block saved
    // after entering the frame), whatever the throw point held. An entry loop's blocks have one throughout, whatever
    // their predecessors outside it held, since the loop entered it before it began. A tail copy shares its offsets with
    // the original, so an offset is entered only when it is in every copy. Also the blocks entered at their end.
    private static (ImmutableHashSet<int> Offsets, HashSet<StructuredBlockId> AtEnd) Entered(
        StructuredMethod method,
        HashSet<StructuredBlockId> publishing,
        HashSet<int> publishingOffsets,
        Dictionary<StructuredExceptionGroupId, List<StructuredBlockId>> entries,
        ImmutableHashSet<StructuredExceptionGroupId> eager,
        HashSet<StructuredBlockId> loopBlocks)
    {
        var fixedStart = new Dictionary<StructuredBlockId, bool> { [method.EntryBlock] = false };
        foreach (var (id, groupEntries) in entries)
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
            foreach (var next in StructuredBlockEdges.Successors(method.Blocks[block].Exit))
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
            foreach (var offset in block.Instructions.Select(static instruction => instruction.Offset).Concat(StructuredBlockEdges.ExitOffset(block.Exit)))
            {
                offsets[offset] = (!offsets.TryGetValue(offset, out var known) || known) && entered;
                if (publishingOffsets.Contains(offset)) entered = true;
            }
        }
        return (offsets.Where(static pair => pair.Value).Select(static pair => pair.Key).ToImmutableHashSet(),
            [.. method.Blocks.Keys.Where(id => atStart[id] || publishing.Contains(id))]);
    }

    // Whether a block the goal accepts is reachable from the starts, through no block avoided (a start included), along
    // normal successors.
    private static bool Reaches(
        StructuredMethod method,
        IEnumerable<StructuredBlockId> starts,
        HashSet<StructuredBlockId> avoiding,
        Func<StructuredBlockId, bool> goal)
    {
        var seen = new HashSet<StructuredBlockId>();
        var pending = new Stack<StructuredBlockId>();
        foreach (var start in starts)
        {
            if (!avoiding.Contains(start) && seen.Add(start)) pending.Push(start);
        }
        while (pending.TryPop(out var block))
        {
            if (goal(block)) return true;
            foreach (var next in StructuredBlockEdges.Successors(method.Blocks[block].Exit))
            {
                if (!avoiding.Contains(next) && seen.Add(next)) pending.Push(next);
            }
        }
        return false;
    }
}

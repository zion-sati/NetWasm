// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;

// A variable's root slot is written once, before a loop, where the loop never assigns the variable and every safepoint a
// pass can reach publishes it there: the slot then keeps that write on every path into the loop and round it, and
// RootValueElisionPlanner, which proves so block by block, skips the writes inside. Without it, each pass writes the
// slots again, since the path into the loop has not written them. Where it has, no pass writes them (RootValueElisions),
// and a write before the loop would only repeat that one.
//
// A safepoint on a pass that does not publish the variable gives its slot to another or clears it, a handler's entry is
// reached from anywhere in its block, and a loop with a block that also runs outside it is entered past the writes: such
// a loop keeps its own. So does one that some pass goes round without publishing: a write before it could cost more than
// it saves. A block that cannot go round again, as one that throws, is on no pass and decides nothing.
internal sealed class LoopRootPublicationPlanner(
    IStructuredBlockPredecessorReader predecessors,
    IFallbackPublicationClassifier fallbacks) : ILoopRootPublicationPlanner
{
    private readonly IStructuredBlockPredecessorReader _predecessors = predecessors ?? throw new ArgumentNullException(nameof(predecessors));
    private readonly IFallbackPublicationClassifier _fallbacks = fallbacks ?? throw new ArgumentNullException(nameof(fallbacks));

    public ImmutableArray<LoopRootPublication> Plan(StructuredMethod method, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(context);
        // A filter environment's funclets write into this frame, and a frame entered inside an arm is not there yet.
        if (context.RootSlotCount == 0 || context.IsFilterFunclet || !context.FilterEnvironment.IsEmpty ||
            context.TerminalBranchValueFramePlacement is not null)
        {
            return [];
        }
        var loops = StructuredLoopRegions.Collect(method);
        if (loops.IsEmpty) return [];
        var flow = _predecessors.Read(method);
        var deferring = _fallbacks.Classify(method, context);
        var written = new Dictionary<StructuredRegion, HashSet<RootSource>>(ReferenceEqualityComparer.Instance);
        var planned = ImmutableArray.CreateBuilder<LoopRootPublication>();
        foreach (var loop in loops)
        {
            if (!loop.Exclusive || !IsFrameEntered(loop, context)) continue;
            var roots = Roots(method, context, loop, flow, deferring)
                .Where(source => !loop.Enclosing.Any(outer => written.TryGetValue(outer, out var held) && held.Contains(source)))
                .ToHashSet();
            if (roots.Count == 0) continue;
            written.Add(loop.Region, roots);
            planned.Add(new(loop.Region, loop.Blocks,
                [.. roots.Select(source => new LoopRoot(context.RootMap.Slots[source], source)).OrderBy(static root => root.Slot)]));
        }
        return planned.ToImmutable();
    }

    // A lazily entered frame is there before a loop that enters it first, and all through one.
    private static bool IsFrameEntered(StructuredLoopRegion loop, MethodEmissionContext context) =>
        context.LazyRootFrame is not { } lazy || lazy.EntryLoops.Contains(loop.Region) || loop.Enclosing.Any(lazy.EntryLoops.Contains);

    // Whether a safepoint in the loop writes the variable to its slot.
    private static bool IsWritten(StructuredMethod method, MethodEmissionContext context, StructuredLoopRegion loop, RootSource source) =>
        loop.Blocks.SelectMany(block => Instructions(method.Blocks[block])).Any(instruction =>
            context.RootMap.Safepoints.TryGetValue(instruction.Offset, out var point) && point.Roots.Contains(source) &&
            !(context.RootValueElisions.TryGetValue(instruction.Offset, out var held) && held.Contains(context.RootMap.Slots[source])));

    // The variables every safepoint on the loop's passes publishes, which no instruction in the loop assigns.
    private static IEnumerable<RootSource> Roots(StructuredMethod method, MethodEmissionContext context, StructuredLoopRegion loop,
        StructuredBlockPredecessors flow, ImmutableHashSet<int> deferring)
    {
        var entries = loop.Blocks.Where(block => flow.Predecessors[block].Any(from => !loop.Blocks.Contains(from))).ToArray();
        var passes = Reaching(entries, loop, flow, static _ => true);
        if (passes.Overlaps(flow.Opaque)) return [];
        HashSet<RootSource>? published = null;
        var publishing = new HashSet<StructuredBlockId>();
        foreach (var block in passes)
        {
            foreach (var instruction in Instructions(method.Blocks[block]))
            {
                // Such an access publishes its own way, after which no slot's value is known.
                if (context.ManagedAggregateValues.Plan.Accesses.ContainsKey(instruction.Offset)) return [];
                if (!context.RootMap.Safepoints.TryGetValue(instruction.Offset, out var point)) continue;
                if (!point.ConstructorCallRoots.IsEmpty) return [];
                if (published is null) published = [.. point.Roots];
                else published.IntersectWith(point.Roots);
                if (published.Count == 0) return [];
                if (!deferring.Contains(instruction.Offset)) publishing.Add(block);
            }
        }
        if (published is null) return [];
        // Whether a pass goes round through blocks that publish nothing.
        var silent = entries.Where(entry => !publishing.Contains(entry)).ToArray();
        if (Reaching(silent, loop, flow, block => !publishing.Contains(block)).Overlaps(silent)) return [];
        var assigned = loop.Blocks.SelectMany(block => Instructions(method.Blocks[block])).Select(Assigned).ToHashSet();
        return published.Where(source => RootValueElisionPlanner.IsStable(source, context) &&
            source.Kind is RootSourceKind.Local or RootSourceKind.Argument && !assigned.Contains(source) &&
            IsWritten(method, context, loop, source));
    }

    // The blocks of the loop that a target is reached from through blocks the predicate follows, a target among them
    // where it is reached again.
    private static HashSet<StructuredBlockId> Reaching(IEnumerable<StructuredBlockId> targets, StructuredLoopRegion loop,
        StructuredBlockPredecessors flow, Func<StructuredBlockId, bool> follows)
    {
        var reaching = new HashSet<StructuredBlockId>();
        var pending = new Stack<StructuredBlockId>(targets);
        while (pending.TryPop(out var block))
        {
            foreach (var from in flow.Predecessors[block])
            {
                if (loop.Blocks.Contains(from) && follows(from) && reaching.Add(from)) pending.Push(from);
            }
        }
        return reaching;
    }

    private static IEnumerable<CilInstruction> Instructions(StructuredBlockDefinition block) =>
        block.Exit is StructuredTerminalExit terminal ? block.Instructions.Append(terminal.Instruction) : block.Instructions;

    private static RootSource? Assigned(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.StoreLocal => new(RootSourceKind.Local, CilOperandReader.GetIndex(instruction)),
        CilOperation.StoreArgument => new(RootSourceKind.Argument, CilOperandReader.GetIndex(instruction)),
        _ => null,
    };
}

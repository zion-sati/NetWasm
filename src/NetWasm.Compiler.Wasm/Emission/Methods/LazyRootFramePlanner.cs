// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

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
// publish into the parent's frame) and a root frame placed in a branch arm.
internal sealed class LazyRootFramePlanner(
    IPublicationSiteReader sites,
    IUnpublishedReturnFinder unpublishedReturns,
    IPublicationReachReader reach,
    IEntryLoopSelector entryLoopSelector,
    IEnteredFrameAnalyzer enteredFrames) : ILazyRootFramePlanner
{
    private readonly IPublicationSiteReader _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IUnpublishedReturnFinder _unpublishedReturns = unpublishedReturns ??
        throw new ArgumentNullException(nameof(unpublishedReturns));
    private readonly IPublicationReachReader _reach = reach ?? throw new ArgumentNullException(nameof(reach));
    private readonly IEntryLoopSelector _entryLoopSelector = entryLoopSelector ??
        throw new ArgumentNullException(nameof(entryLoopSelector));
    private readonly IEnteredFrameAnalyzer _enteredFrames = enteredFrames ??
        throw new ArgumentNullException(nameof(enteredFrames));

    public LazyRootFramePlan? Plan(StructuredMethod method, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(context);
        if (context.RootSlotCount == 0 || !context.FilterEnvironment.IsEmpty ||
            HasPlacedRoots(context) || context.IsFilterFunclet || method.Blocks.IsEmpty)
        {
            return null;
        }

        // Some path from entry to a return publishes nothing.
        if (_sites.Read(method, context) is not { } sites || !_unpublishedReturns.Find(method, sites.Publishing))
        {
            return null;
        }

        // A handler path that may enter the frame, an allocation's fallback included, needs it entered before the block.
        var predecessors = StructuredBlockEdges.Predecessors(method);
        var reaching = _reach.Read(method, predecessors, sites.MayPublish);
        var eagerGroups = StructuredBlockEdges.HandlerEntries(method)
            .Where(pair => pair.Value.Any(reaching.Contains))
            .Select(static pair => pair.Key)
            .ToImmutableHashSet();
        var entryLoops = _entryLoopSelector.Select(method, sites.PublishingOffsets);
        var entered = _enteredFrames.Analyze(method, sites, eagerGroups, [.. entryLoops.SelectMany(static loop => loop.Blocks)]);
        // A loop every path already reaches entered needs no entry of its own; dropping it changes no block's state, since
        // each of its blocks still has every predecessor entered at its end. A loop that holds the method's first block is
        // also reached from the caller, which has entered nothing, so it keeps its entry.
        return new(eagerGroups, entered.Offsets)
        {
            EntryLoops = ImmutableHashSet.CreateRange<StructuredRegion>(ReferenceEqualityComparer.Instance, entryLoops
                .Where(loop => loop.Blocks.Contains(method.EntryBlock) || !loop.Blocks.All(block => predecessors[block]
                    .All(predecessor => loop.Blocks.Contains(predecessor) || entered.AtEnd.Contains(predecessor))))
                .Select(static loop => loop.Region)),
        };
    }

    // A root frame entered with a branch's side has its place. One beside a value frame that is entered so has not, unless
    // an authoritative variable lives in that frame on its side: an entry there would copy what its register held before.
    private static bool HasPlacedRoots(MethodEmissionContext context) => context.TerminalBranchValueFramePlacement?.Plan is { } placed &&
        (placed.DefersRootFrame || context.AuthoritativeRootSlots.Keys.Any(source =>
            source.Kind == RootSourceKind.Local && placed.IncomingScalarLocals.Contains(source.Index)));
}

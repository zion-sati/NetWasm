// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A protected block that needs a dispatcher for its ways on takes this one only where it holds them all
// (ExceptionRegionSequenceStepExecutor). So a loop with one of them in its cycle is laid out by the dispatcher, and one in
// the code after a loop, a return that both come to say, stays the dispatcher's block.
internal sealed class DispatcherLoopIslandSelector : IDispatcherLoopIslandSelector
{
    public ImmutableHashSet<int> Select(
        ControlFlowStructuringState state,
        int? entry,
        ImmutableHashSet<int> component,
        ImmutableHashSet<int> allowed,
        ImmutableHashSet<int> dispatcherOwnedBlocks)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(allowed);
        ArgumentNullException.ThrowIfNull(dispatcherOwnedBlocks);

        if (entry is not int entryBlock ||
            !dispatcherOwnedBlocks.Contains(entryBlock))
        {
            return [];
        }

        var waysOn = WaysOn(state, component);

        // Each loop's blocks are looked up in the sets: IsSubsetOf would copy and walk the method-sized ones for every
        // loop of the method.
        var candidates = state.LoopsByHeader.Values
            .Where(loop => Within(loop, component) && Within(loop, allowed) && Within(loop, dispatcherOwnedBlocks))
            .Where(loop => !loop.Component.Contains(entryBlock))
            .Where(loop => !loop.Component.Any(
                state.DispatchersByNode.ContainsKey))
            .Where(loop => !loop.CoreComponent.Any(block => IsWayOnInto(loop, block)))
            .ToArray();
        var nonOverlapping = candidates
            .Where(candidate => candidates.All(other =>
                candidate.Header == other.Header ||
                !candidate.Component.Overlaps(other.Component) ||
                candidate.Component.IsSubsetOf(other.Component) ||
                other.Component.IsSubsetOf(candidate.Component)))
            .ToArray();

        return nonOverlapping
            .Where(candidate => !nonOverlapping.Any(other =>
                candidate.Header != other.Header &&
                candidate.Component.IsProperSubsetOf(other.Component)))
            .SelectMany(loop => loop.Component.Where(block => !IsWayOnInto(loop, block)))
            .ToImmutableHashSet();

        bool IsWayOnInto(LoopRegion loop, int block) =>
            waysOn[block].Any(protectedBlock => !loop.BodyComponent.Contains(protectedBlock) &&
                !loop.ConditionExitComponent.Contains(protectedBlock));
    }

    // Where the protected blocks in the component that need a dispatcher go on, with those that go on there.
    private static ILookup<int, int> WaysOn(ControlFlowStructuringState state, ImmutableHashSet<int> component) => component
        .Where(state.ExceptionGroupsByEntry.ContainsKey)
        .Where(block => state.ExceptionGroupsByEntry[block].PendingContinuationDispatcher is not null)
        .SelectMany(block => state.ExceptionGroupsByEntry[block].NormalContinuations.Select(continuation =>
            KeyValuePair.Create(state.Graph.GetBlockAtOffset(continuation.TargetOffset).Index, block)))
        .ToLookup(way => way.Key, way => way.Value);

    private static bool Within(LoopRegion loop, ImmutableHashSet<int> blocks) =>
        loop.BodyComponent.All(blocks.Contains) && loop.ConditionExitComponent.All(blocks.Contains);
}

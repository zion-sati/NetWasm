// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

// A dispatcher without an entry block starts at the block a protected block before it selected. An exit that goes back may
// also leave for a place that is no exit of the dispatcher, which a range has no way to say.
internal sealed class DispatcherRangeFinder(
    IDispatcherExitClassifier exits,
    ISequenceBlockFinder sequenceBlocks) : IDispatcherRangeFinder
{
    private readonly IDispatcherExitClassifier _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly ISequenceBlockFinder _sequenceBlocks = sequenceBlocks ?? throw new ArgumentNullException(nameof(sequenceBlocks));

    public StructuringRange? Find(ControlFlowGraph graph, StructuredDispatcherDraft dispatcher)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(dispatcher);
        if (dispatcher.EntryBlock is not int entry)
        {
            return null;
        }
        var own = dispatcher.Blocks.Select(static block => block.Block.Index).ToImmutableHashSet();
        var goingBack = new HashSet<int>();
        var leaving = ImmutableHashSet.CreateBuilder<int>();
        foreach (var exit in dispatcher.Exits)
        {
            switch (_exits.Classify(exit.Body, own))
            {
                case DispatcherExitKind.Leaves:
                    leaving.Add(exit.TargetBlock);
                    break;
                case DispatcherExitKind.GoesBack:
                    goingBack.UnionWith(_sequenceBlocks.Find(exit.Body));
                    break;
                default:
                    return null;
            }
        }
        var targets = leaving.ToImmutable();
        var blocks = own.Union(goingBack);
        return blocks.Contains(entry) &&
            !blocks.Overlaps(targets) &&
            goingBack.All(block => graph.Successors[block].All(next => blocks.Contains(next) || targets.Contains(next)))
                ? new(entry, blocks) { Exits = targets }
                : null;
    }
}

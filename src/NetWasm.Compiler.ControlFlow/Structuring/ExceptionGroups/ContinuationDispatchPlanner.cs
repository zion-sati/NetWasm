// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// A top-level block's continuations after the first are emitted after it, each behind a test of the leave
// that chose it, when none of them can run on into the next: straight-line blocks ending in a return, or a
// closed set of blocks that ends in a return or a throw on every path (TerminalContinuationFinder), whose
// blocks the continuation then owns as it owns straight-line ones. Otherwise a dispatcher takes them all.
internal sealed class ContinuationDispatchPlanner(
    IReturnContinuationClassifier returnContinuations,
    ITerminalContinuationFinder terminalContinuations,
    IContinuationExtentFinder continuationExtents) : IContinuationDispatchPlanner
{
    private readonly IReturnContinuationClassifier _returnContinuations = returnContinuations ?? throw new ArgumentNullException(nameof(returnContinuations));
    private readonly ITerminalContinuationFinder _terminalContinuations = terminalContinuations ?? throw new ArgumentNullException(nameof(terminalContinuations));
    private readonly IContinuationExtentFinder _continuationExtents = continuationExtents ?? throw new ArgumentNullException(nameof(continuationExtents));

    public PendingContinuationDispatcher? Plan(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        int continuationBoundary,
        ContinuationTarget[] targets,
        ImmutableArray<StructuredExceptionContinuationDraft> continuations)
    {
        if (inputs.Tree.Placements.ContainsKey(group) || targets.Any(target => target.Loop is not null))
        {
            return null;
        }
        var graph = inputs.State.Graph;
        var closed = targets
            .Where((_, index) => index > 0 && !_returnContinuations.Classify(continuations[index].Body))
            .Select(target => _terminalContinuations.Find(
                graph,
                target.Offset,
                target.End!.Value,
                [.. targets.Select(other => other.Offset).Where(other => other != target.Offset)],
                group.TryOffset,
                group.TryEnd))
            .ToArray();
        if (closed.All(blocks => blocks is not null))
        {
            foreach (var blocks in closed) inputs.State.ContinuationOwnedBlocks.UnionWith(blocks!);
            return null;
        }
        // The dispatcher takes the code of all the continuations, which ends at the boundary, where it joins the code
        // after it, only if none of them runs past the boundary.
        ImmutableArray<int> offsets = [.. targets.Select(target => target.Offset)];
        return new(offsets, group.Extent, _continuationExtents.End(graph, offsets, group.Extent, continuationBoundary, inputs.MethodEnd));
    }
}

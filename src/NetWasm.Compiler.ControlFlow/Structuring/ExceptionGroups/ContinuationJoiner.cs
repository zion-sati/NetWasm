// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// A group in a loop, a handler or another group's protected code has no dispatcher for its continuations: each is laid out
// by itself. Where two or more run on, what follows the block they meet at is the same code for all, and laid out with each
// it would double with every such group in a row. So they end before that block, and the sequence the group is in goes on
// there. A continuation that starts at the loop's exit or next step only branches there, and one that leaves the parent goes
// on in the parent's. One whose code ends by itself meets none. Where they don't meet, the sequence goes
// on where the one starts that leads to the next protected block. It follows the first one anyway.
internal sealed class ContinuationJoiner(
    IExitJoinCandidateRanker candidates,
    IContinuationBodyVerifier bodies,
    ISelfContainedWayFinder selfContained,
    INextProtectedBlockWayFinder nextProtectedBlock) : IContinuationJoiner
{
    private readonly IExitJoinCandidateRanker _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IContinuationBodyVerifier _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ISelfContainedWayFinder _selfContained =
        selfContained ?? throw new ArgumentNullException(nameof(selfContained));
    private readonly INextProtectedBlockWayFinder _nextProtectedBlock =
        nextProtectedBlock ?? throw new ArgumentNullException(nameof(nextProtectedBlock));

    public JoinedContinuations Join(ExceptionGroupInputs inputs, ExceptionGroupSource group, ContinuationTarget[] targets, int continuationBoundary)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(targets);
        var graph = inputs.State.Graph;
        var placement = inputs.Tree.Placements.GetValueOrDefault(group);
        var (start, end) = placement is null ? (0, inputs.MethodEnd) : (placement.Scope.Start, placement.Scope.End);
        var loop = targets.Where(IsHere).Select(static target => target.Loop).OfType<LoopRegion>()
            .MinBy(static loop => loop.BodyComponent.Count);
        if (targets.Length < 2 || loop is null && placement is null || inputs.IsPart(group)) return new(targets, null);
        ImmutableHashSet<int> stops = loop is null ? [] : [loop.Exit, loop.Continue];
        var runs = targets.Select(Runs).ToArray();
        var alone = _selfContained.Find(
            graph,
            [.. targets.Where((_, index) => runs[index]).Select(Block).Distinct()],
            block => !stops.Contains(block) && IsWithin(graph.GetBlock(block).StartOffset));
        runs = [.. runs.Select((ran, index) => ran && !alone.Contains(Block(targets[index])))];
        var running = new RunningContinuations(
            [.. targets.Where((_, index) => runs[index]).Select(Block).Distinct()],
            stops,
            Math.Min(group.Extent, targets.Where((_, index) => runs[index]).Select(target => target.Offset).DefaultIfEmpty(end).Min()),
            end);
        var meetings = running.Entries.Length > 1
            ? _candidates.Rank(graph, running.Entries, running.Stops, loop?.BodyComponent ?? graph.ReachableBlocks)
            : [];
        var later = running.Entries.Where(entry => !runs[0] || entry != Block(targets[0])).ToArray();
        var join = meetings
            .Concat(_nextProtectedBlock.Find(graph, later, group.Extent, continuationBoundary, stops))
            .Where(candidate => _bodies.Verify(inputs, group, running, candidate))
            .Select(candidate => (int?)candidate)
            .FirstOrDefault();
        return join is null ? new(targets, null) : new([.. targets.Select(Ended)], join);

        int Block(ContinuationTarget target) => graph.GetBlockAtOffset(target.Offset).Index;

        bool IsWithin(int offset) => offset >= start && offset < end;

        bool IsHere(ContinuationTarget target) => IsWithin(target.Offset);

        bool Runs(ContinuationTarget target) =>
            target.Loop?.Header == loop?.Header &&
            IsHere(target) &&
            (loop is null || Block(target) != loop.Exit && Block(target) != loop.Continue);

        // The first continuation's code no longer follows the group, so one that only branches to the loop's next step has to.
        ContinuationTarget Ended(ContinuationTarget target, int index) =>
            runs[index] ? target with { End = Block(target) == join ? null : end, Join = join }
            : index == 0 && IsHere(target) ? target with { End = target.End ?? end }
            : target;
    }
}

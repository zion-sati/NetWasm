// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// A group in a loop, a handler or another group's protected code has no dispatcher for its continuations: each is laid out
// by itself. Where two or more run on, what follows the block they meet at is the same code for all, and laid out with each
// it would double with every such group in a row. So they end before that block, and the sequence the group is in goes on
// there. A continuation that starts at the loop's exit or next step only branches there, and one that leaves the parent goes
// on in the parent's.
internal sealed class ContinuationJoiner(
    IExitJoinCandidateRanker candidates,
    IContinuationBodyVerifier bodies) : IContinuationJoiner
{
    private readonly IExitJoinCandidateRanker _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IContinuationBodyVerifier _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public JoinedContinuations Join(ExceptionGroupInputs inputs, ExceptionGroupSource group, ContinuationTarget[] targets)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(targets);
        var graph = inputs.State.Graph;
        var placement = inputs.Tree.Placements.GetValueOrDefault(group);
        var loop = targets.Length > 1 ? targets[0].Loop : null;
        if (targets.Length < 2 || loop is null && placement is null || inputs.IsPart(group)) return new(targets, null);
        var (start, end) = placement is null ? (0, inputs.MethodEnd) : (placement.Scope.Start, placement.Scope.End);
        var runs = targets.Select(Runs).ToArray();
        var running = new RunningContinuations(
            [.. targets.Where((_, index) => runs[index]).Select(Block).Distinct()],
            loop is null ? [] : [loop.Exit, loop.Continue],
            Math.Min(group.Extent, targets.Where((_, index) => runs[index]).Select(target => target.Offset).DefaultIfEmpty(end).Min()),
            end);
        if (running.Entries.Length < 2) return new(targets, null);
        var join = _candidates.Rank(graph, running.Entries, running.Stops, loop?.BodyComponent ?? graph.ReachableBlocks)
            .Where(candidate => _bodies.Verify(inputs, group, running, candidate))
            .Select(candidate => (int?)candidate)
            .FirstOrDefault();
        return join is null ? new(targets, null) : new([.. targets.Select(Ended)], join);

        int Block(ContinuationTarget target) => graph.GetBlockAtOffset(target.Offset).Index;

        bool IsHere(ContinuationTarget target) => target.Offset >= start && target.Offset < end;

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

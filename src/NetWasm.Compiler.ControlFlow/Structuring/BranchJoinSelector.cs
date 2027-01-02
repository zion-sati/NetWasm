// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class BranchJoinSelector(
    ICommonReachableBlockFinder joins,
    IReachableBlockFinder reachableBlocks,
    IControlFlowDistanceFinder distances,
    IBranchReachabilityOverlapClassifier overlaps,
    IControlFlowSubgraphCycleClassifier cycles,
    BranchPrefixDuplicationPolicy duplicationPolicy =
        BranchPrefixDuplicationPolicy.SizeAware) : IBranchJoinSelector
{
    private const int SizeAwareMaximumDuplicatedPrefixBlockCount = 3;

    private readonly ICommonReachableBlockFinder _joins = joins ??
        throw new ArgumentNullException(nameof(joins));
    private readonly IReachableBlockFinder _reachableBlocks = reachableBlocks ??
        throw new ArgumentNullException(nameof(reachableBlocks));
    private readonly IControlFlowDistanceFinder _distances = distances ??
        throw new ArgumentNullException(nameof(distances));
    private readonly IBranchReachabilityOverlapClassifier _overlaps = overlaps ??
        throw new ArgumentNullException(nameof(overlaps));
    private readonly IControlFlowSubgraphCycleClassifier _cycles = cycles ??
        throw new ArgumentNullException(nameof(cycles));
    private readonly int? _maximumDuplicatedPrefixBlockCount =
        duplicationPolicy switch
        {
            BranchPrefixDuplicationPolicy.Disabled => 0,
            BranchPrefixDuplicationPolicy.SizeAware =>
                SizeAwareMaximumDuplicatedPrefixBlockCount,
            BranchPrefixDuplicationPolicy.Speed => null,
            _ => throw new ArgumentOutOfRangeException(nameof(duplicationPolicy)),
        };

    public BranchJoinSelection Select(BranchJoinSelectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.State);
        ArgumentNullException.ThrowIfNull(request.AllowedBlocks);

        var terminalTransfers = ImmutableHashSet.CreateBuilder<int>();
        if (request.ContinueTarget is int continueTarget)
        {
            terminalTransfers.Add(continueTarget);
        }
        if (request.BreakTarget is int breakTarget)
        {
            terminalTransfers.Add(breakTarget);
        }
        var terminals = terminalTransfers.ToImmutable();
        var analysisBlocks = request.AllowedBlocks.Except(terminals);
        var strictJoin = _joins.Find(
            request.State,
            request.First,
            request.Second,
            request.Stop,
            analysisBlocks);
        var initialJoin = IsValidStop(
                request,
                analysisBlocks,
                terminals)
            ? request.Stop
            : strictJoin;
        if (!_overlaps.Classify(
                request.State,
                request.First,
                request.Second,
                initialJoin,
                analysisBlocks))
        {
            return new(initialJoin, analysisBlocks, terminals, []);
        }

        var candidate = FindCandidate(request, analysisBlocks, terminals);
        return candidate ?? new(initialJoin, analysisBlocks, terminals, []);
    }

    private bool IsValidStop(
        BranchJoinSelectionRequest request,
        ImmutableHashSet<int> analysisBlocks,
        ImmutableHashSet<int> terminalTransfers)
    {
        if (request.Stop is not int stop)
        {
            return false;
        }
        var firstPrefix = _reachableBlocks.Find(
            request.State,
            request.First,
            stop,
            analysisBlocks);
        var secondPrefix = _reachableBlocks.Find(
            request.State,
            request.Second,
            stop,
            analysisBlocks);
        var firstReachesStop = ReachesStop(
            request.State,
            request.First,
            stop,
            firstPrefix);
        var secondReachesStop = ReachesStop(
            request.State,
            request.Second,
            stop,
            secondPrefix);
        return (firstReachesStop || secondReachesStop) &&
            IsClosedPrefix(
                request,
                request.First,
                stop,
                firstPrefix,
                analysisBlocks,
                terminalTransfers) &&
            IsClosedPrefix(
                request,
                request.Second,
                stop,
                secondPrefix,
                analysisBlocks,
                terminalTransfers);
    }

    private static bool ReachesStop(
        ControlFlowStructuringState state,
        int start,
        int stop,
        ImmutableHashSet<int> prefix) =>
        start == stop ||
        prefix.Any(block => state.Graph.Successors[block].Contains(stop));

    private static bool IsClosedPrefix(
        BranchJoinSelectionRequest request,
        int start,
        int stop,
        ImmutableHashSet<int> prefix,
        ImmutableHashSet<int> analysisBlocks,
        ImmutableHashSet<int> terminalTransfers)
    {
        if (start == stop || terminalTransfers.Contains(start))
        {
            return true;
        }
        if (!analysisBlocks.Contains(start))
        {
            return false;
        }
        foreach (var block in prefix)
        {
            foreach (var successor in request.State.Graph.Successors[block])
            {
                if (successor == stop ||
                    prefix.Contains(successor) ||
                    (request.Stop == stop && !request.AllowedBlocks.Contains(successor)) ||
                    terminalTransfers.Contains(successor))
                {
                    continue;
                }
                return false;
            }
        }
        return true;
    }

    // Above the most any search tries in ordinary code (measured at Oz: SharpCompress compiled from source 539, the
    // libraries-async workload 151, the async workload 75), so those choices stand; a runtime-async method entering
    // hundreds of protected blocks from its dispatch tried thousands per search (4,400 at 400 awaits).
    internal const int MaximumCandidates = 1024;

    private BranchJoinSelection? FindCandidate(
        BranchJoinSelectionRequest request,
        ImmutableHashSet<int> analysisBlocks,
        ImmutableHashSet<int> terminalTransfers)
    {
        var firstDistances = _distances.Find(
            request.State,
            request.First,
            request.Stop,
            analysisBlocks);
        var secondDistances = _distances.Find(
            request.State,
            request.Second,
            request.Stop,
            analysisBlocks);
        // The best candidate has the fewest duplicated blocks, then the shortest combined and longest single distance,
        // then the lowest block. Candidates are built in distance order, so the first without duplicated blocks is the
        // best of all and ends the search; otherwise the earliest with the fewest duplicated blocks is. Each candidate
        // walks the region, so a search that finds none among the region's blocks costs the region's size squared: the
        // search stops after MaximumCandidates, keeping the best so far. From the second candidate on, one that lies off
        // either start's CandidatePath is rejected without its walks (it counts as tried, as before). Once the blocks that
        // both starts reach before a candidate have decided about it, so is every other but those blocks themselves: on the
        // way to it the starts share all of them too, or it leads back to one of them, so it is rejected as well, or no better.
        BranchJoinSelection? best = null;
        var tried = 0;
        HashSet<int>? firstPath = null;
        HashSet<int>? secondPath = null;
        ImmutableHashSet<int>? shared = null;
        foreach (var join in firstDistances.Keys
            .Where(secondDistances.ContainsKey)
            .OrderBy(join => firstDistances[join] + secondDistances[join])
            .ThenBy(join => Math.Max(firstDistances[join], secondDistances[join]))
            .ThenBy(join => join))
        {
            if (++tried > MaximumCandidates)
            {
                break;
            }
            if (tried == 2)
            {
                firstPath = CandidatePath(request, request.First, analysisBlocks, terminalTransfers);
                secondPath = CandidatePath(request, request.Second, analysisBlocks, terminalTransfers);
            }
            if (join != request.Stop &&
                (firstPath is not null && !firstPath.Contains(join) || secondPath is not null && !secondPath.Contains(join)))
            {
                continue;
            }
            if (shared is not null && !shared.Contains(join))
            {
                continue;
            }
            var candidate = CreateCandidate(request, join, analysisBlocks, terminalTransfers, out var deciding);
            if (deciding is not null)
            {
                shared = shared is null ? deciding : shared.Intersect(deciding);
            }
            if (candidate is null)
            {
                continue;
            }
            if (candidate.DuplicatedPrefixBlocks.IsEmpty)
            {
                return candidate;
            }
            if (best is null || candidate.DuplicatedPrefixBlocks.Count < best.DuplicatedPrefixBlocks.Count)
            {
                best = candidate;
            }
        }
        return best;
    }

    // The blocks on one shortest path from a start to the nearest block that rejects every candidate the path avoids,
    // or null when the start reaches none. Such a block is the stop, or one with an edge out of the allowed blocks that
    // is not a terminal transfer. A candidate other than the stop that lies off the path leaves that block in the
    // start's prefix (the prefix walk follows the continuation graph, whose edges include the graph's), so the prefix
    // holds the stop or is not closed and CreateCandidate rejects it. A start outside the analysis blocks that is not a
    // terminal transfer is closed only as the candidate itself. One walk of the start's reach.
    private static HashSet<int>? CandidatePath(
        BranchJoinSelectionRequest request,
        int start,
        ImmutableHashSet<int> analysisBlocks,
        ImmutableHashSet<int> terminalTransfers)
    {
        if (terminalTransfers.Contains(start))
        {
            return null;
        }
        if (!analysisBlocks.Contains(start))
        {
            return [start];
        }
        var parents = new Dictionary<int, int> { [start] = -1 };
        var pending = new Queue<int>();
        pending.Enqueue(start);
        while (pending.TryDequeue(out var block))
        {
            if (block == request.Stop || request.State.Graph.Successors[block].Any(successor =>
                    !request.AllowedBlocks.Contains(successor) && !terminalTransfers.Contains(successor)))
            {
                var path = new HashSet<int>();
                for (var at = block; at != -1; at = parents[at])
                {
                    path.Add(at);
                }
                return path;
            }
            foreach (var successor in request.State.ContinuationGraph.Successors[block])
            {
                if (analysisBlocks.Contains(successor) && parents.TryAdd(successor, block))
                {
                    pending.Enqueue(successor);
                }
            }
        }
        return null;
    }

    // Deciding: the blocks that both starts reach before the candidate, when it is taken with them or rejected for them.
    private BranchJoinSelection? CreateCandidate(
        BranchJoinSelectionRequest request,
        int candidate,
        ImmutableHashSet<int> analysisBlocks,
        ImmutableHashSet<int> terminalTransfers,
        out ImmutableHashSet<int>? deciding)
    {
        deciding = null;
        // Candidate-bounded walks must not absorb the caller's continuation.
        // The enclosing sequence still owns and emits everything from its stop.
        var firstPrefix = _reachableBlocks.Find(
            request.State,
            request.First,
            candidate,
            analysisBlocks);
        if (Rejects(request, request.First, candidate, firstPrefix, analysisBlocks, terminalTransfers))
        {
            return null;
        }
        var secondPrefix = _reachableBlocks.Find(
            request.State,
            request.Second,
            candidate,
            analysisBlocks);
        if (Rejects(request, request.Second, candidate, secondPrefix, analysisBlocks, terminalTransfers))
        {
            return null;
        }
        var duplicated = firstPrefix.Intersect(secondPrefix);
        if (!duplicated.IsEmpty)
        {
            deciding = duplicated;
            if ((_maximumDuplicatedPrefixBlockCount is int maximumDuplicatedPrefixBlockCount &&
                duplicated.Count > maximumDuplicatedPrefixBlockCount) ||
                !CanDuplicate(request, duplicated, firstPrefix.Union(secondPrefix), candidate, terminalTransfers))
            {
                return null;
            }
        }
        var continuation = _reachableBlocks.Find(
            request.State,
            candidate,
            request.Stop,
            analysisBlocks);
        if (firstPrefix.Overlaps(continuation) || secondPrefix.Overlaps(continuation))
        {
            deciding = null;
            return null;
        }

        return new(candidate, analysisBlocks, terminalTransfers, duplicated);
    }

    // Whether what one start reaches before the candidate leaves it another way, or holds the enclosing sequence's stop.
    private static bool Rejects(
        BranchJoinSelectionRequest request,
        int start,
        int candidate,
        ImmutableHashSet<int> prefix,
        ImmutableHashSet<int> analysisBlocks,
        ImmutableHashSet<int> terminalTransfers) =>
        request.Stop is int stop && prefix.Contains(stop) ||
        !IsClosedPrefix(request, start, candidate, prefix, analysisBlocks, terminalTransfers);

    private bool CanDuplicate(
        BranchJoinSelectionRequest request,
        ImmutableHashSet<int> duplicated,
        ImmutableHashSet<int> prefixes,
        int join,
        ImmutableHashSet<int> terminalTransfers)
    {
        if (!request.State.Graph.MethodBody.ExceptionRegions.IsEmpty ||
            duplicated.Any(request.State.LoopsByHeader.ContainsKey) ||
            duplicated.Any(request.State.DispatchersByNode.ContainsKey) ||
            _cycles.Classify(request.State.Graph, duplicated))
        {
            return false;
        }

        foreach (var block in duplicated)
        {
            // External predecessors are permitted because structured branches
            // create occurrences and the ownership projector selects one body
            // definition. The duplicated prefix must still be closed on its
            // outgoing side so one occurrence cannot escape into foreign flow.
            if (request.State.Graph.Successors[block].Any(successor =>
                    successor != join &&
                    !prefixes.Contains(successor) &&
                    !terminalTransfers.Contains(successor)))
            {
                return false;
            }
        }
        return true;
    }

}

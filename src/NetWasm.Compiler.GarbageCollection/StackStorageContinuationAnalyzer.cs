// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Continuations;

namespace NetWasm.Compiler.GarbageCollection;

// Strategy: derive analysis-only semantic EH continuations. Filters search
// before cleanup unwinds; a shared cleanup unions its registered destinations.
internal sealed class StackStorageContinuationAnalyzer(
    ITryChainFinder chains,
    ICleanupEndFinder cleanupEnds,
    IFilterBlockFinder filterBlocks,
    ILeaveEdgeWriter leaves,
    IThrowEdgeWriter throws,
    IExceptionalTransferClassifier transfers) : IStackStorageContinuationAnalyzer
{
    private readonly ITryChainFinder _chains = chains ?? throw new ArgumentNullException(nameof(chains));
    private readonly ICleanupEndFinder _cleanupEnds = cleanupEnds ?? throw new ArgumentNullException(nameof(cleanupEnds));
    private readonly IFilterBlockFinder _filterBlocks = filterBlocks ?? throw new ArgumentNullException(nameof(filterBlocks));
    private readonly ILeaveEdgeWriter _leaves = leaves ?? throw new ArgumentNullException(nameof(leaves));
    private readonly IThrowEdgeWriter _throws = throws ?? throw new ArgumentNullException(nameof(throws));
    private readonly IExceptionalTransferClassifier _transfers = transfers ??
        throw new ArgumentNullException(nameof(transfers));

    // The protected blocks around each origin come from one sweep over the origins in offset order, and each cleanup
    // handler's innermost endfinally blocks and each filter's blocks are found once: the cost is the method's blocks and
    // regions times their nesting, not every region and block for every leave and every throwing block.
    public StackStorageContinuations Analyze(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var graph = method.ControlFlow.Graph;
        var reachable = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)).ToArray();
        var leaves = reachable.Where(block => block.Terminator.Operation == CilOperation.Leave).ToArray();
        var flow = Flow(graph, method.Body.ExceptionRegions, reachable, leaves);
        var inFilter = flow.FilterBlocks.SelectMany(blocks => blocks).Select(block => block.Index).ToHashSet();
        foreach (var block in leaves) _leaves.Write(flow, block);
        foreach (var block in reachable)
        {
            if (flow.Throwing.Contains(block.Index) && !inFilter.Contains(block.Index)) _throws.Write(flow, block);
        }
        return new(Freeze(flow.Normal), Freeze(flow.Exceptional));
    }

    private ExceptionFlow Flow(
        ControlFlowGraph graph, ImmutableArray<CilExceptionRegion> regions, BasicBlock[] reachable, BasicBlock[] leaves)
    {
        // Every offset a route starts from: leave instructions and the starts of blocks that may throw.
        var origins = reachable.Select(block => block.StartOffset)
            .Concat(leaves.Select(block => block.Terminator.Offset))
            .ToHashSet();
        var chains = _chains.Find(regions, origins);
        return new(
            graph,
            regions,
            chains,
            // A route passes only the finally and fault regions of its chain, so it scans them, not every region around
            // its origin once per handler it routes to.
            chains.ToDictionary(pair => pair.Key, pair => pair.Value
                .Where(index => regions[index].Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
                .ToArray()),
            _cleanupEnds.Find(regions, reachable),
            _filterBlocks.Find(regions, reachable),
            // Each block's instructions are read once.
            reachable
                .Where(block => block.Instructions.Any(_transfers.MayTransfer))
                .Select(block => block.Index)
                .ToHashSet(),
            graph.Blocks.ToDictionary(block => block.Index,
                block => graph.Successors[block.Index].Select(index => new StackStorageFlowEdge(index, false)).ToHashSet()),
            graph.Blocks.ToDictionary(block => block.Index, _ => new HashSet<StackStorageFlowEdge>()));
    }

    private static ImmutableDictionary<int, ImmutableArray<StackStorageFlowEdge>> Freeze(
        IReadOnlyDictionary<int, HashSet<StackStorageFlowEdge>> edges) => edges.ToImmutableDictionary(pair => pair.Key,
        pair => pair.Value.OrderBy(edge => edge.Block).ThenBy(edge => edge.ResetStack).ToImmutableArray());
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// Whether a method can return after a point that collects. From a point that continues (an allocation, or a call that
// may return after collecting) the rest of its block runs, then its successors, normal and exceptional. A point that
// collects only by raising (the runtime allocates the exception, or a callee allocates it and throws) continues only
// at the handlers of the protected blocks around it. A finally or fault an exception enters ends in endfinally, which
// keeps unwinding, so it returns nothing; a finally a leave runs goes on to the leave's target (the graph's finally
// edges), so what collects in it, or in the protected block before the leave, may return. A filter's handler runs after
// its filter, though endfilter has no successor.
public sealed class CollectionReturnPathAnalyzer : ICollectionReturnPathAnalyzer
{
    public CollectionReturnPaths Analyze(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var graph = method.ControlFlow.Graph;
        var blocks = graph.Blocks;
        var blockAtStart = new Dictionary<int, int>(blocks.Length);
        foreach (var block in blocks) blockAtStart[block.StartOffset] = block.Index;

        // Predecessors over normal, exceptional and finally edges, and from each filter to its handler.
        var predecessors = new List<int>[blocks.Length];
        for (var index = 0; index < blocks.Length; index++) predecessors[index] = [];
        foreach (var block in blocks)
        {
            foreach (var next in graph.Successors[block.Index]) predecessors[next].Add(block.Index);
            foreach (var next in graph.ExceptionalSuccessors[block.Index]) predecessors[next].Add(block.Index);
            foreach (var next in graph.FinallySuccessors[block.Index]) predecessors[next].Add(block.Index);
        }
        // The finally and fault handlers an exception enters, which keep unwinding after it.
        var unwinding = new HashSet<int>();
        foreach (var region in method.Body.ExceptionRegions)
        {
            if (region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
            {
                unwinding.Add(blockAtStart[region.HandlerOffset]);
            }
        }
        foreach (var region in method.Body.ExceptionRegions)
        {
            if (region.FilterOffset is { } filter &&
                blockAtStart.TryGetValue(filter, out var filterBlock) &&
                blockAtStart.TryGetValue(region.HandlerOffset, out var handlerBlock))
            {
                predecessors[handlerBlock].Add(filterBlock);
            }
        }

        var reachesReturn = new bool[blocks.Length];
        var pending = new Stack<int>();
        foreach (var block in blocks)
        {
            if (block.Terminator.Operation != CilOperation.Return) continue;
            reachesReturn[block.Index] = true;
            pending.Push(block.Index);
        }
        while (pending.TryPop(out var block))
        {
            foreach (var previous in predecessors[block])
            {
                if (reachesReturn[previous]) continue;
                reachesReturn[previous] = true;
                pending.Push(previous);
            }
        }

        var returning = ImmutableHashSet.CreateBuilder<int>();
        var returnsAfterRaising = false;
        foreach (var block in blocks)
        {
            if (reachesReturn[block.Index])
            {
                foreach (var instruction in block.Instructions) returning.Add(instruction.Offset);
            }
            foreach (var handler in graph.ExceptionalSuccessors[block.Index])
            {
                returnsAfterRaising |= !unwinding.Contains(handler) && reachesReturn[handler];
            }
        }
        return new(returning.ToImmutable(), returnsAfterRaising);
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class LoopContinueTargetFinder(
    ICommonReachableBlockFinder joins,
    IReachableBlockFinder reachableBlocks) : ILoopContinueTargetFinder
{
    private readonly ICommonReachableBlockFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IReachableBlockFinder _reachableBlocks = reachableBlocks ?? throw new ArgumentNullException(nameof(reachableBlocks));

    public int Find(ControlFlowStructuringState state,
        ControlFlowGraph graph,
        ImmutableHashSet<int> component,
        ImmutableHashSet<int> body,
        int header)
    {
        var leaveTargets = component
            .Select(graph.GetBlock)
            .Where(block => block.Terminator.Operation == CilOperation.Leave)
            .Select(block => ((CilOperand.BranchTarget)block.Terminator.Operand).Offset)
            .Select(offset => graph.GetBlockAtOffset(offset).Index)
            .Distinct()
            .ToArray();
        var internalTargets = leaveTargets
            .Where(component.Contains)
            .ToArray();
        if (leaveTargets.Length <= 1 || internalTargets.Length == 0)
        {
            return header;
        }
        var candidate = _joins.Find(state,
            internalTargets,
            header,
            component).GetValueOrDefault(header);
        if (candidate == header)
        {
            return header;
        }

        // The code from the continue target on runs after the loop's body, where a break has no target, so it may only
        // go back to the header or end the method. Code there that leaves the loop, as the test of a do loop does, is
        // part of the body instead, which then continues at the header.
        var afterCandidate = _reachableBlocks.Find(
            state.ContinuationGraph, candidate, ImmutableHashSet.Create(header), body);
        if (afterCandidate.Any(block => state.ContinuationGraph.Successors[block].Any(successor => !body.Contains(successor))))
        {
            return header;
        }

        // A shared exception-leave destination need not be a shared latch for
        // ordinary back edges. A bypass would re-enter the loop header while
        // structuring its body, instead of reaching the selected continue point.
        // Code that runs both before and after it, as an inner loop it is in the
        // middle of does, would be laid out in the body and again after it, each
        // copy going round to the other.
        var stops = ImmutableHashSet.Create(candidate);
        return state.ContinuationGraph.Successors[header]
            .Where(component.Contains)
            .Select(start => _reachableBlocks.Find(state.ContinuationGraph, start, stops, component))
            .Any(beforeCandidate => beforeCandidate.Contains(header) || beforeCandidate.Overlaps(afterCandidate))
            ? header
            : candidate;
    }
}

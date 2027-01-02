// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// In a method with an exception filter no local is taken to end with a region.
internal sealed class RegionLocalVerifier(IControlFlowGraphBuilder graphs) : IRegionLocalVerifier
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));

    public bool EndsWith(CilMethodBody body, int local, CilExceptionRegion region)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(region);
        if (body.ExceptionRegions.Any(static clause => clause.Kind == CilExceptionRegionKind.Filter)) return false;
        var graph = _graphs.Build(body);
        var inside = graph.Blocks.Where(block => region.Protects(block.StartOffset) || region.Handles(block.StartOffset))
            .Select(static block => block.Index).ToArray();
        var seen = inside.ToHashSet();
        var pending = new Stack<int>(inside.SelectMany(block => After(graph, block)).Where(seen.Add));
        while (pending.TryPop(out var block))
        {
            var first = graph.Blocks[block].Instructions.FirstOrDefault(instruction =>
                instruction.Operand is CilOperand.Index { Value: var accessed } && accessed == local &&
                instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal);
            if (first is { Operation: CilOperation.LoadLocal }) return false;
            // An exception from before the store leaves the local as it was.
            foreach (var next in (first is null ? After(graph, block) : graph.ExceptionalSuccessors[block]).Where(seen.Add)) pending.Push(next);
        }
        return true;
    }

    private static IEnumerable<int> After(ControlFlowGraph graph, int block) =>
        [.. graph.Successors[block], .. graph.ExceptionalSuccessors[block], .. graph.FinallySuccessors[block]];
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

internal sealed class FlowPredecessorFinder : IFlowPredecessorFinder
{
    private readonly IFlowEdgeFinder _instructions;
    private readonly IFlowEdgeFinder _filterEnds;
    private readonly IFlowEdgeFinder _protectedBlocks;

    public FlowPredecessorFinder(IFlowEdgeFinder instructions, IFlowEdgeFinder filterEnds, IFlowEdgeFinder protectedBlocks)
    {
        _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
        _filterEnds = filterEnds ?? throw new ArgumentNullException(nameof(filterEnds));
        _protectedBlocks = protectedBlocks ?? throw new ArgumentNullException(nameof(protectedBlocks));
    }

    public IReadOnlyList<IReadOnlyList<int>> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions)
    {
        ArgumentNullException.ThrowIfNull(body);
        var predecessors = new List<int>[body.Instructions.Length + 1];
        for (var position = 0; position < predecessors.Length; position++) predecessors[position] = [];
        foreach (var finder in new[] { _instructions, _filterEnds, _protectedBlocks })
        {
            foreach (var (source, target) in finder.Find(body, positions)) predecessors[target].Add(source);
        }
        return predecessors;
    }
}

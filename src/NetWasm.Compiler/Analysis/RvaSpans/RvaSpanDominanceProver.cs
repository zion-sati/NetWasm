// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal sealed class RvaSpanDominanceProver(
    IControlFlowGraphBuilder graphs,
    IControlFlowDominanceAnalyzer dominance) : IRvaSpanDominanceProver
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));

    public RvaSpanCandidates Prove(CilMethodBody body, RvaSpanCandidates candidates)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(candidates);
        var instructions = body.Instructions;
        var graph = _graphs.Build(body);
        var blocks = graph.Blocks
            .SelectMany(block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
            .ToDictionary(pair => pair.Offset, pair => pair.Index);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var definitions = new Dictionary<int, RvaSpanDefinition>();
        var uses = new Dictionary<int, IReadOnlyList<int>>();
        foreach (var (local, definition) in candidates.Definitions)
        {
            var definingBlock = blocks[instructions[definition.Store].Offset];
            if (!candidates.Uses[local].All(use => blocks[instructions[use].Offset] is var block &&
                    (block == definingBlock
                        ? use > definition.Store
                        : dominators.TryGetValue(block, out var blockDominators) &&
                            blockDominators.Contains(definingBlock))))
            {
                continue;
            }
            definitions.Add(local, definition);
            uses.Add(local, candidates.Uses[local]);
        }
        return new(definitions, uses);
    }
}

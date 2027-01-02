// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Each local spreads back from the blocks that read it first, through the blocks that do not store it, so the work is the
// size of the ranges they are live in.
internal sealed class StateLivenessReader : IStateLivenessReader
{
    public ImmutableArray<ImmutableArray<bool>> Read(ControlFlowGraph graph, ImmutableArray<int> locals)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var live = graph.Blocks.Select(_ => new bool[locals.Length]).ToArray();
        for (var position = 0; position < locals.Length; position++)
        {
            var first = graph.Blocks.Select(block => FirstUse(block, locals[position])).ToArray();
            var pending = new Stack<int>(Enumerable.Range(0, first.Length).Where(block => first[block] == CilOperation.LoadLocal));
            while (pending.TryPop(out var block))
            {
                if (live[block][position]) continue;
                live[block][position] = true;
                foreach (var predecessor in graph.Predecessors[block])
                {
                    if (first[predecessor] is null) pending.Push(predecessor);
                }
            }
        }
        return [.. live.Select(static block => ImmutableArray.Create(block))];
    }

    private static CilOperation? FirstUse(BasicBlock block, int local) => block.Instructions
        .FirstOrDefault(instruction => instruction is
        {
            Operation: CilOperation.LoadLocal or CilOperation.StoreLocal,
            Operand: CilOperand.Index { Value: var index },
        } && index == local)?.Operation;
}

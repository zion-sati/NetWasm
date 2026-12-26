// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// Writes the blocks one after another without their nops. A jump to the block that follows goes, one is added where a block
// no longer runs on into its next, and a branch over the block that follows is turned around where it can be.
internal sealed class OrderedBlockWriter(IBranchInverter inverter) : IOrderedBlockWriter
{
    private readonly IBranchInverter _inverter = inverter ?? throw new ArgumentNullException(nameof(inverter));

    public CilMethodBody Write(ControlFlowGraph graph, ImmutableArray<int> order)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var code = new List<CilInstruction>();
        var starts = new Dictionary<int, int>();
        for (var place = 0; place < order.Length; place++)
        {
            var block = graph.Blocks[order[place]];
            starts.Add(block.StartOffset, code.Count);
            code.AddRange(block.Instructions.SkipLast(1).Where(static instruction => instruction.Operation != CilOperation.Nop));
            code.AddRange(End(graph, block, place + 1 < order.Length ? graph.Blocks[order[place + 1]].StartOffset : null));
        }
        return graph.MethodBody with
        {
            Instructions = [.. code.Select((instruction, offset) => instruction with
            {
                Offset = offset,
                NextOffset = offset + 1,
                Operand = RenumberedInstructions.Operand(instruction.Operand, starts),
                OriginalOffset = instruction.SourceOffset,
            })],
        };
    }

    // The block's last instruction, and how it goes on to the block after it in the method.
    private IEnumerable<CilInstruction> End(ControlFlowGraph graph, BasicBlock block, int? following)
    {
        var last = block.Terminator;
        var target = (last.Operand as CilOperand.BranchTarget)?.Offset;
        if (last.Operation == CilOperation.Branch) return target == following ? [] : [last];
        IEnumerable<CilInstruction> kept = last.Operation == CilOperation.Nop ? [] : [last];
        if (last.NextOffset == following || !graph.Successors[block.Index].Any(next => graph.Blocks[next].StartOffset == last.NextOffset))
        {
            return kept;
        }
        var onward = new CilOperand.BranchTarget(last.NextOffset);
        return target == following && _inverter.Invert(last.Operation) is { } inverted
            ? [last with { Operation = inverted, Operand = onward }]
            : [.. kept, last with { Operation = CilOperation.Branch, Operand = onward }];
    }
}

// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// Writes the blocks one after another without their nops. A jump to the block that follows goes, one is added where a block
// no longer runs on into its next, and a branch over the block that follows is turned around where it can be. The blocks of
// an exception region have to be in one piece.
internal sealed class OrderedBlockWriter(IBranchInverter inverter) : IOrderedBlockWriter
{
    private readonly IBranchInverter _inverter = inverter ?? throw new ArgumentNullException(nameof(inverter));

    public CilMethodBody Write(ControlFlowGraph graph, ImmutableArray<int> order)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var code = new List<CilInstruction>();
        var starts = new Dictionary<int, int>();
        // Where each block was put and, by that place, where its code ends.
        var places = new Dictionary<int, int>();
        var ends = new int[order.Length];
        var regions = graph.MethodBody.ExceptionRegions;
        for (var place = 0; place < order.Length; place++)
        {
            var block = graph.Blocks[order[place]];
            starts.Add(block.StartOffset, code.Count);
            code.AddRange(block.Instructions.SkipLast(1).Where(static instruction => instruction.Operation != CilOperation.Nop));
            code.AddRange(End(block, place + 1 < order.Length ? graph.Blocks[order[place + 1]].StartOffset : null));
            // A region is entered from the code before it and holds some, so each block beside one does too.
            if (!regions.IsEmpty && code.Count == starts[block.StartOffset]) code.Add(InstructionSpans.Synthetic(block.Terminator, CilOperation.Nop, new CilOperand.None()));
            places.Add(block.Index, place);
            ends[place] = code.Count;
        }
        var written = new int[graph.Blocks.Length + 1];
        for (var block = 0; block < graph.Blocks.Length; block++) written[block + 1] = written[block] + (places.ContainsKey(block) ? 1 : 0);
        return graph.MethodBody with
        {
            Instructions = [.. code.Select((instruction, offset) => instruction with
            {
                Offset = offset,
                NextOffset = offset + 1,
                Operand = RenumberedInstructions.Operand(instruction.Operand, starts),
                OriginalOffset = instruction.SourceOffset,
            })],
            ExceptionRegions = [.. regions.Where(region => starts.ContainsKey(region.TryOffset)).Select(region => region with
            {
                TryOffset = starts[region.TryOffset],
                TryLength = Length(region.TryOffset, region.TryLength),
                HandlerOffset = starts[region.HandlerOffset],
                HandlerLength = Length(region.HandlerOffset, region.HandlerLength),
                FilterOffset = region.FilterOffset is { } filter ? starts[filter] : null,
            })],
        };

        // The blocks of the range that are written stand together, the one at its start first.
        int Length(int offset, int length)
        {
            var end = offset + length;
            var first = graph.GetBlockAtOffset(offset).Index;
            var next = end == graph.Blocks[^1].Terminator.NextOffset ? graph.Blocks.Length : graph.GetBlockAtOffset(end).Index;
            return ends[places[first] + written[next] - written[first] - 1] - starts[offset];
        }
    }

    // The block's last instruction, and how it goes on to the block after it in the method.
    private IEnumerable<CilInstruction> End(BasicBlock block, int? following)
    {
        var last = block.Terminator;
        var target = (last.Operand as CilOperand.BranchTarget)?.Offset;
        if (last.Operation == CilOperation.Branch) return target == following ? [] : [last];
        IEnumerable<CilInstruction> kept = last.Operation == CilOperation.Nop ? [] : [last];
        if (last.NextOffset == following || !ControlTransfers.FallsThrough(last)) return kept;
        var onward = new CilOperand.BranchTarget(last.NextOffset);
        return target == following && _inverter.Invert(last.Operation) is { } inverted
            ? [last with { Operation = inverted, Operand = onward }]
            : [.. kept, last with { Operation = CilOperation.Branch, Operand = onward }];
    }
}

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
        var ends = new Dictionary<int, int>();
        var regions = graph.MethodBody.ExceptionRegions;
        for (var place = 0; place < order.Length; place++)
        {
            var block = graph.Blocks[order[place]];
            starts.Add(block.StartOffset, code.Count);
            code.AddRange(block.Instructions.SkipLast(1).Where(static instruction => instruction.Operation != CilOperation.Nop));
            code.AddRange(End(block, place + 1 < order.Length ? graph.Blocks[order[place + 1]].StartOffset : null));
            // A region is entered from the code before it and holds some, so each block beside one does too.
            if (!regions.IsEmpty && code.Count == starts[block.StartOffset]) code.Add(InstructionSpans.Synthetic(block.Terminator, CilOperation.Nop, new CilOperand.None()));
            ends.Add(block.Terminator.NextOffset, code.Count);
        }
        // Where the last code of a region is not written, the region ends with what is written of it.
        var last = 0;
        foreach (var block in graph.Blocks) last = ends[block.Terminator.NextOffset] = ends.GetValueOrDefault(block.Terminator.NextOffset, last);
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
                TryLength = ends[region.TryOffset + region.TryLength] - starts[region.TryOffset],
                HandlerOffset = starts[region.HandlerOffset],
                HandlerLength = ends[region.HandlerOffset + region.HandlerLength] - starts[region.HandlerOffset],
                FilterOffset = region.FilterOffset is { } filter ? starts[filter] : null,
            })],
        };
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

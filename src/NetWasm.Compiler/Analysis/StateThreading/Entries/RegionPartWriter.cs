// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A protected part is entered from an instruction that does nothing right before it, as a protected block is entered from
// the code before it, and left with a leave, which runs no fault handler.
internal sealed class RegionPartWriter(ISplitTargetReader targets) : IRegionPartWriter
{
    private readonly ISplitTargetReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public void Write(LabeledCode code, RegionSplit split, int part)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(split);
        var (entry, blocks, isProtected) = split.Parts[part];
        if (isProtected)
        {
            code.Starts.Add(new CodeLabel.Landing(part), code.Instructions.Count);
            code.Instructions.Add(new(InstructionSpans.Synthetic(split.Graph.Blocks[entry].Instructions[0], CilOperation.Nop, new CilOperand.None())));
        }
        // The block that enters the part comes first.
        int[] order = [entry, .. blocks.Where(block => block != entry)];
        var exits = new List<(int Block, CodeLabel Target)>();
        for (var place = 0; place < order.Length; place++)
        {
            var block = split.Graph.Blocks[order[place]];
            code.Starts.Add(new CodeLabel.Block(block.Index), code.Instructions.Count);
            foreach (var instruction in block.Instructions.SkipLast(1)) code.Instructions.Add(new(instruction));
            End(code, split, part, block, place + 1 < order.Length ? order[place + 1] : null, exits);
            code.Ends.Add(new CodeLabel.Block(block.Index), code.Instructions.Count);
        }
        foreach (var (block, target) in exits)
        {
            code.Starts.Add(new CodeLabel.Exit(block), code.Instructions.Count);
            code.Instructions.Add(new(split.Graph.Blocks[block].Terminator with { Operation = CilOperation.Leave }, target));
        }
        if (isProtected) code.Ends.Add(new CodeLabel.Landing(part), code.Instructions.Count);
    }

    // The block's last instruction, and how it goes on to the block after it in the method.
    private void End(LabeledCode code, RegionSplit split, int part, BasicBlock block, int? following, List<(int, CodeLabel)> exits)
    {
        var last = block.Terminator;
        var isProtected = split.Parts[part].IsProtected;
        if (last.Operand is CilOperand.BranchTarget { Offset: var offset })
        {
            var (target, stays) = Aim(split.Graph.GetBlockAtOffset(offset).Index);
            if (last.Operation is CilOperation.Branch or CilOperation.Leave)
            {
                // A leave of the region alone runs no handler, so code that needs none branches.
                var leaves = last.Operation == CilOperation.Leave ? isProtected || LeavesAnother(split, last.Offset, offset) : isProtected && !stays;
                code.Instructions.Add(new(last with { Operation = leaves ? CilOperation.Leave : CilOperation.Branch }, target));
                return;
            }
            if (isProtected && !stays)
            {
                exits.Add((block.Index, target));
                target = new CodeLabel.Exit(block.Index);
            }
            code.Instructions.Add(new(last, target));
        }
        else
        {
            code.Instructions.Add(new(last));
        }
        var next = split.Graph.Successors[block.Index].FirstOrDefault(to => split.Graph.Blocks[to].StartOffset == last.NextOffset, -1);
        if (next < 0 || next == following) return;
        var (onward, staysOn) = Aim(next);
        code.Instructions.Add(new(last with { Operation = isProtected && !staysOn ? CilOperation.Leave : CilOperation.Branch }, onward));

        (CodeLabel Target, bool Stays) Aim(int to) => split.PartOf.TryGetValue(to, out var other) && other == part
            ? (new CodeLabel.Block(to), true)
            : (_targets.Read(split, to), false);
    }

    private static bool LeavesAnother(RegionSplit split, int source, int target) => split.Graph.MethodBody.ExceptionRegions.Any(region =>
        !ReferenceEquals(region, split.Region) &&
        (Holds(region.TryOffset, region.TryLength, source) && !Holds(region.TryOffset, region.TryLength, target) ||
            Holds(region.HandlerOffset, region.HandlerLength, source) && !Holds(region.HandlerOffset, region.HandlerLength, target)));

    private static bool Holds(int start, int length, int offset) => offset >= start && offset < start + length;
}

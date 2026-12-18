// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The targets of the leaves that take control out of a group normally. Only the blocks inside the group's own try and
// handlers are read, found by a binary search over the method's block starts (sorted once per graph), and its
// children's ranges are skipped by a binary search over them: the cost is the group's own code, not the method's for
// every group.
internal sealed class NormalLeaveTargetFinder : INormalLeaveTargetFinder
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ControlFlowGraph, BasicBlock[]> s_byStart =
        new();

    // A leave that leaves a group leaves each child it lies in: out of the group's try, it is out of a child there, and
    // out of all the group's ranges, out of a child in a handler. So a child's targets hold every leave of its code that
    // leaves the group, and the group reads its own code only: the blocks of its try and handlers outside its children's
    // ranges (code between a child's try and its handlers stays the group's to read). Built children first, the
    // method's code is read once and each target passed up as far as it leaves.
    public int[] Find(ControlFlowStructuringState state,
        IEnumerable<CilExceptionRegion> regions,
        IReadOnlyCollection<NestedLeaveTargets> children)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(children);
        var array = regions.ToArray();
        var tryOffset = array[0].TryOffset;
        var tryEnd = checked(tryOffset + array[0].TryLength);
        (int Start, int End)[] ranges = [.. array
            .Select(region => (
                region.HandlerOffset,
                checked(region.HandlerOffset + region.HandlerLength)))
            .Prepend((tryOffset, tryEnd))];
        // The children's own ranges in order: their targets cover the blocks there.
        var covered = children
            .SelectMany(child => child.Group.Regions
                .Select(region => (Start: region.HandlerOffset, End: checked(region.HandlerOffset + region.HandlerLength)))
                .Prepend((Start: child.Group.TryOffset, End: child.Group.TryEnd)))
            .Distinct()
            .OrderBy(range => range.Start)
            .ToArray();
        var blocks = s_byStart.GetValue(state.Graph, graph => [.. graph.Blocks.OrderBy(block => block.StartOffset)]);
        var targets = new HashSet<int>();
        foreach (var (start, end) in ranges)
        {
            var index = FirstAtOrAfter(blocks, start);
            while (index < blocks.Length && blocks[index].StartOffset < end)
            {
                var block = blocks[index];
                if (CoveringEnd(covered, block.StartOffset) is int coveredEnd)
                {
                    index = FirstAtOrAfter(blocks, coveredEnd);
                    continue;
                }
                index++;
                if (!state.Graph.ReachableBlocks.Contains(block.Index)) continue;
                // Each of the group's own leaves leaves the group: LeaveRewriter makes a leave that exits no block a
                // branch, a leave never enters a handler, and the try reentry lowerer gives a catch's leave into its own
                // try an entry point outside the try. A leave that stays would make a continuation inside the group.
                foreach (var instruction in block.Instructions)
                {
                    if (instruction.Operation != CilOperation.Leave) continue;
                    var target = ((CilOperand.BranchTarget)instruction.Operand).Offset;
                    if (InAny(ranges, target))
                    {
                        throw new InvalidOperationException(
                            $"The leave at IL_{instruction.Offset:x4} stays in its exception group; a leave that exits " +
                            "no block reaches structuring as a branch.");
                    }
                    targets.Add(target);
                }
            }
        }
        foreach (var child in children)
        {
            foreach (var target in child.Targets)
            {
                if (child.InHandler ? !InAny(ranges, target) : target < tryOffset || target >= tryEnd) targets.Add(target);
            }
        }
        return [.. targets.Order()];
    }

    // The end of the range holding the offset, when one does.
    private static int? CoveringEnd((int Start, int End)[] ranges, int offset)
    {
        var low = 0;
        var high = ranges.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (ranges[middle].Start <= offset) low = middle + 1;
            else high = middle;
        }
        return low > 0 && offset < ranges[low - 1].End ? ranges[low - 1].End : null;
    }

    private static bool InAny((int Start, int End)[] ranges, int offset)
    {
        foreach (var (start, end) in ranges)
        {
            if (offset >= start && offset < end) return true;
        }
        return false;
    }

    private static int FirstAtOrAfter(BasicBlock[] blocks, int offset)
    {
        var low = 0;
        var high = blocks.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (blocks[middle].StartOffset < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}

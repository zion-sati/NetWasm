// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal sealed class ExceptionalSuccessorFinder(IExceptionalTransferClassifier transfers) : IExceptionalSuccessorFinder
{
    private readonly IExceptionalTransferClassifier _transfers = transfers ??
        throw new ArgumentNullException(nameof(transfers));

    public ImmutableArray<int>[] Find(CilMethodBody body, CutBlocks cut)
    {
        var (blocks, blockAtOffset) = cut;
        // Blocks in offset order meet the protected blocks overlapping them, kept open from where each starts until a
        // block starts at or past its end: each block reads only its own regions, not every region of the method.
        var result = new ImmutableArray<int>[blocks.Length];
        var targets = new List<int>();
        var regions = body.ExceptionRegions;
        var byStart = Enumerable.Range(0, regions.Length).OrderBy(index => regions[index].TryOffset).ToArray();
        var open = new List<int>();
        var next = 0;
        // Every block holds an instruction: Build cuts each at the next leader after its first.
        var throwing = new List<int>();
        foreach (var block in blocks.OrderBy(block => block.StartOffset))
        {
            targets.Clear();
            var first = block.Instructions[0].Offset;
            var last = block.Instructions[^1].Offset;
            while (next < byStart.Length && regions[byStart[next]].TryOffset <= last) open.Add(byStart[next++]);
            open.RemoveAll(index => regions[index].TryOffset + regions[index].TryLength <= first);
            // Outside every protected block nothing the block throws goes to a handler here.
            if (open.Count == 0)
            {
                result[block.Index] = [];
                continue;
            }
            // The offsets of the block's instructions that may transfer control exceptionally, in order, found once:
            // a region holds one when the first at or after its try's start lies before its end.
            throwing.Clear();
            foreach (var instruction in block.Instructions)
            {
                if (_transfers.MayTransfer(instruction))
                {
                    throwing.Add(instruction.Offset);
                }
            }
            if (throwing.Count != 0)
            {
                foreach (var index in open)
                {
                    var region = regions[index];
                    var at = throwing.BinarySearch(region.TryOffset);
                    if (at < 0) at = ~at;
                    if (at < throwing.Count && throwing[at] < region.TryOffset + region.TryLength)
                    {
                        targets.Add(blockAtOffset[region.FilterOffset ?? region.HandlerOffset]);
                    }
                }
            }
            result[block.Index] = SortedDistinct(targets);
        }
        return result;
    }

    private static ImmutableArray<int> SortedDistinct(List<int> values)
    {
        if (values.Count == 0) return [];
        if (values.Count == 1) return [values[0]];
        values.Sort();
        var builder = ImmutableArray.CreateBuilder<int>(values.Count);
        foreach (var value in values)
        {
            if (builder.Count == 0 || builder[^1] != value) builder.Add(value);
        }
        return builder.ToImmutable();
    }
}
